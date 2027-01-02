package vn.umi.codexlink;

import android.content.*;
import android.net.wifi.WifiManager;
import android.os.Build;
import android.os.SystemClock;
import android.util.Base64;
import org.json.*;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.util.concurrent.*;
import java.util.function.Consumer;
import java.util.function.BiConsumer;
import javax.net.ssl.SSLSocket;

final class Link {
    static final int USB=42761, BEACON=42762, PHONE=42763;
    private final Context app;
    private final Consumer<String> emit;
    private final Consumer<JSONObject> events;
    private final RemoteRoutes routes;
    private final HostChecks checks;
    final MediaTransfer media;
    final DataBudget budget;
    private final BiConsumer<Session,JSONObject> authenticate;
    private String powerRid="",powerAction="",routeNote="";
    private volatile Session confirming;
    private long powerDeadline,remoteRetry,localUntil=now()+3200;
    private volatile int remoteFailures;
    private long routeRevision;
    private Reconnect.Attempt attempt;
    private Future<?> connecting;
    // Keep blocking DNS, WSS and TLS reads off the discovery and recovery timer.
    private final ExecutorService connections=new ThreadPoolExecutor(0,4,20,TimeUnit.SECONDS,new SynchronousQueue<>());
    private volatile boolean uiVisible;
    volatile boolean monitorForeground;
    private final SharedPreferences prefs;
    private final ScheduledExecutorService pool=Executors.newScheduledThreadPool(7);
    private final ExecutorService writer=Executors.newSingleThreadExecutor();
    private final ConcurrentHashMap<String,Host> seen=new ConcurrentHashMap<>();
    private final String label;
    private final boolean voice;
    private volatile boolean closed,foreground,started,manual,working,confirmLocal,confirmedPC;
    private volatile long browseUntil;
    private volatile String selected,mode,status="scanning",code="",error="",ip="",joining="",expected="",display="";
    private volatile long retryAt,startedAt,manualUntil;
    private volatile int generation;
    private volatile Identity identity;
    private volatile Session live,handshaking;
    private volatile PairInvite invitation;
    private boolean pcApproved,needPairAck;
    private volatile DatagramSocket discovery;
    private volatile ServerSocket listener;
    private volatile WifiManager.MulticastLock multicast;
    private WifiManager.WifiLock latencyLock;
    private String savingScope="";
    synchronized void monitorSaving(String scope){
        savingScope=scope;
        updatePowerMode();
    }
    private volatile JSONObject stats;

    static JSONObject obj(Object... entries) {
        JSONObject object=new JSONObject();
        try {for(int i=0;i<entries.length;i+=2)object.put((String)entries[i],entries[i+1]);}
        catch(JSONException ignored){}
        return object;
    }
    static long now(){return SystemClock.elapsedRealtime();}
    static final class Host {
        final String id,name,via,nonce;
        final InetAddress address;
        final int port;
        final long at=now();
        final boolean pair;
        Host(String id,String name,String via,InetAddress address,int port,String nonce,boolean pair) {
            this.id=id;this.name=name;this.via=via;this.address=address;this.port=port;this.nonce=nonce;this.pair=pair;
        }
    }
    static final class Session {
        final SSLSocket tls;
        private final Socket tcp;
        final Reconnect.Pulse pulse=new Reconnect.Pulse(now());
        final PcChoice.Delivery delivery=new PcChoice.Delivery();
        final DataInputStream in;
        final DataOutputStream out;
        final String pin,id,via;
        final String connection=UUID.randomUUID().toString();
        final int gen;
        private final DataBudget budget;
        boolean power,registered,enrolling,yogaBook;
        volatile boolean audio,metrics,screenshot;
        volatile String monitorScope="";
        volatile boolean countdown;
        Session(Identity identity,Socket tcp,String via,int gen,String expected,DataBudget limit)throws Exception{
            boolean usb="usb".equals(via)&&tcp.getInetAddress()!=null&&tcp.getInetAddress().isLoopbackAddress();
            budget=usb?null:Objects.requireNonNull(limit);
            if(budget!=null&&!"remote".equals(via))budget.connection(false);
            this.tcp=tcp;this.via=via;this.gen=gen;tls=identity.wrap(tcp,expected);
            pin=Identity.hash(tls.getSession().getPeerCertificates()[0].getEncoded());id=pin.substring(0,24);
            in=new DataInputStream(new BufferedInputStream(tls.getInputStream(),16384));
            out=new DataOutputStream(new BufferedOutputStream(tls.getOutputStream(),8192));
        }
        byte[] readBytes()throws Exception{return readBytes(3*1024*1024);}
        private byte[] readBytes(int max)throws Exception{
            if(budget!=null&&budget.paused())throw new DataBudget.Limit();
            int size=in.readInt();if(size<2||size>max)throw new IOException("size");
            byte[] buf=new byte[size];
            if(budget==null)in.readFully(buf);
            else MonthlyUsage.readFrame(in,buf,budget::received);
            pulse.frame(now());
            return buf;
        }
        JSONObject readSmall()throws Exception{return new JSONObject(new String(readBytes(2048),StandardCharsets.UTF_8));}
        synchronized void sendBytes(byte[] bytes)throws IOException{
            if(budget!=null)budget.sending(bytes.length);
            out.writeInt(bytes.length);out.write(bytes);out.flush();
        }
        synchronized void send(JSONObject json)throws IOException{
            byte[] bytes=json.toString().getBytes(StandardCharsets.UTF_8);
            if(bytes.length>1220000)throw new IOException("size");
            sendBytes(bytes);
        }
        void close(){
            // A TLS close can wait behind a blocked write. Break the actual
            // transport first so the shared writer can service the next session.
            try{tcp.close();}catch(Exception ignored){}
            try{tls.close();}catch(Exception ignored){}
        }
    }
    String hostName(){return display;}
    Link(Context context,Consumer<String> out,Consumer<JSONObject> events,BiConsumer<Session,JSONObject> auth){
        app=context.getApplicationContext();emit=out;this.events=events;prefs=app.getSharedPreferences("link-v1",Context.MODE_PRIVATE);
        budget=new DataBudget(app,emit);routeRevision=budget.routeRevision();
        routes=new RemoteRoutes(prefs,budget);
        checks=new HostChecks(this,prefs,routes,budget);authenticate=auth;
        media=new MediaTransfer(app,emit,s->uiVisible&&same(s),writer,pool,budget);
        String model=Build.MODEL;
        if(!model.toLowerCase(Locale.ROOT).contains(Build.MANUFACTURER.toLowerCase(Locale.ROOT)))model=Build.MANUFACTURER+" "+model;
        label=model;
        voice=new android.content.Intent(android.speech.RecognizerIntent.ACTION_RECOGNIZE_SPEECH).resolveActivity(app.getPackageManager())!=null;
        selected=prefs.getString("last","");mode=prefs.getString("mode."+selected,prefs.getString("mode","auto"));
        if("remote".equals(mode)&&!routes.available(selected))mode="auto";
        if(!selected.isEmpty()){status="reconnecting";display=prefs.getString("name."+selected,"PC");}
    }
    void ready(){
        if(!started){
            started=true;
            pool.execute(()->{
                try{
                    identity=new Identity();
                    pool.execute(this::discover);pool.execute(this::acceptLoop);
                    pool.scheduleWithFixedDelay(this::tick,0,700,TimeUnit.MILLISECONDS);
                    pool.scheduleWithFixedDelay(this::usbProbe,0,2900,TimeUnit.MILLISECONDS);
                }catch(Exception e){fail("Không tạo được danh tính Android. Hãy mở khóa máy và thử lại.");}
            });
        }
        publish();media.settings();budget.status();
        if(live!=null)transmit(obj("op","sync"));
    }
    boolean same(Session s){return s!=null&&s==live&&s.gen==generation&&!closed&&foreground;}
    String deviceId(){return identity.kid;}
    private void clearChallenge(){confirming=null;powerRid="";powerAction="";powerDeadline=0;}
    synchronized void powerError(String rid,String message){
        if(powerRid.equals(rid))clearChallenge();
        emit.accept(obj("kind","powerError","rid",rid,"message",message).toString());
    }
    synchronized void confirmPower(Session s,JSONObject proof){
        String rid=proof.optString("rid");
        if(!same(s)||s!=confirming||!powerRid.equals(rid)||!powerAction.equals(proof.optString("action"))||
            !s.power||!s.registered||("yogaSleep".equals(powerAction)&&!s.yogaBook)||now()>powerDeadline){powerError(rid,"Phiên xác nhận đã hết hạn.");return;}
        clearChallenge();transmit(proof);
    }
    private void requestPower(JSONObject cmd){
        Session s=live;
        String rid=cmd.optString("rid"),action=cmd.optString("action");
        if("yogaSleep".equals(action)&&(s==null||!s.yogaBook||s.countdown)){
            powerError(rid,"Kiểm tra liên kết Yoga Book trên PC.");return;
        }
        if(!same(s)||!uiVisible||!s.power||!s.registered||rid.isEmpty()||rid.length()>80||PowerAuth.title(action).isEmpty()){
            powerError(rid,"Cần kết nối và bật quyền Nguồn PC trước.");return;
        }
        if(confirming!=null&&now()<powerDeadline){powerError(rid,"Đang chờ xác nhận trước đó.");return;}
        confirming=s;powerRid=rid;powerAction=action;powerDeadline=now()+60000;
        transmit(obj("op","powerPrepare","action",action,"rid",rid));
    }
    boolean monitorOwner(String id,String scope){
        Session s=live;
        return same(s)&&monitorForeground&&uiVisible&&s.id.equals(id)&&!scope.isEmpty()&&scope.equals(s.monitorScope);
    }
    private static boolean monitorAllowed(Session s,String op){
        if("monitorShot".equals(op))return s.screenshot;
        if("audioSet".equals(op))return s.audio;
        return "monitorRead".equals(op)&&(s.metrics||s.audio||s.screenshot);
    }
    private void monitor(JSONObject msg,String intended){
        Session s=live;
        String scope=msg.optString("scope"),rid=msg.optString("rid");
        String op=msg.optString("op");
        long consent=msg.optLong("paidRevision",-1);
        msg.remove("paidRevision");
        if(s==null||!monitorOwner(intended,scope)||s!=live||!monitorAllowed(s,op))return;
        long requested=android.os.SystemClock.elapsedRealtime();
        writer.execute(()->{
            if(s!=live||!monitorOwner(intended,scope)||!monitorAllowed(s,op)||
                android.os.SystemClock.elapsedRealtime()-requested>3500)return;
            if(!"usb".equals(s.via)&&!budget.monitorAllowed(consent)){budget.status();return;}
            try{s.send(msg);}
            catch(IOException error){
                if(s==live)emit.accept(obj("kind","monitorError","host",s.id,"scope",scope,"rid",rid,
                    "message",error instanceof DataBudget.Limit?DataBudget.STOP:"Mất kết nối với PC.").toString());
                s.close();
            }
        });
    }
    private void controls(Session s,JSONObject msg){
        JSONObject monitor=msg.optJSONObject("monitor");
        s.monitorScope=monitor==null?"":monitor.optString("scope");
        s.metrics=monitor!=null&&monitor.optBoolean("metrics");
        s.audio=monitor!=null&&monitor.optBoolean("audio");
        s.screenshot=monitor!=null&&monitor.optBoolean("screenshot");
        s.power=msg.optBoolean("power");s.registered=msg.optBoolean("registered");
        s.yogaBook=s.power&&s.registered&&msg.optBoolean("yogaBook");
        s.countdown=msg.optJSONObject("pending")!=null;
        if(!s.power||(!s.yogaBook&&"yogaSleep".equals(powerAction)))clearChallenge();
        if(s.power&&!s.registered&&!s.enrolling&&!"remote".equals(s.via)){
            s.enrolling=true;
            pool.execute(()->{
                try{
                    String key=PowerAuth.key();
                    synchronized(this){
                        if(same(s)&&s.power&&!s.registered)transmit(obj("op","powerKey","rid","enroll","publicKey",key));
                    }
                }catch(Exception e){
                    synchronized(this){if(same(s))powerError("enroll","Cài mã khóa màn hình rồi kết nối lại với PC.");}
                }
            });
        }
        if(!s.power||s.registered)s.enrolling=false;
    }
    private void resetRoute(){
        remoteFailures=0;remoteRetry=0;retryAt=0;routeNote="";localUntil=now()+3200;
    }
    synchronized void checksChanged(){if(browsing())publish();}
    private boolean browsing(){return uiVisible&&now()<browseUntil;}
    private boolean discoverable(){return foreground&&!idleConnection()&&(!"remote".equals(mode)||manual||browsing());}
    private String nickname(String id){return prefs.getString("alias."+id,"");}
    private boolean useRemote(){return ("remote".equals(mode)||"auto".equals(mode))&&routes.available(selected)&&known(selected).length()==64;}
    private boolean useWifi(){return "auto".equals(mode)||"wifi".equals(mode);}
    private boolean waitingForRemote(){
        return "auto".equals(mode)&&live==null&&working&&"remote".equals(joining)&&handshaking==null;
    }
    private boolean canDialLocal(){
        Session s=live;
        return s==null||"auto".equals(mode)&&"remote".equals(s.via)&&!s.countdown&&confirming==null&&!idleConnection()&&!s.delivery.waiting(now());
    }
    synchronized void foreground(boolean value){
        foreground=value;
        if(!value){
            synchronized(this){cancelConnections();if(!selected.isEmpty())status="reconnecting";}
            closeDiscovery();
        } else if(started) {
            if(live==null&&!working)resetRoute();
            publish();pool.execute(this::tick);pool.execute(this::usbProbe);
            if(live!=null)transmit(obj("op","sync"));
        }
    }
    private String known(String id){return prefs.getString("pin."+id,"");}
    synchronized void visible(boolean visible){
        uiVisible=visible;if(!visible){browseUntil=0;checks.stop();media.clear(true);budget.flush();}updatePowerMode();
        if(!visible&&(manual||invitation!=null||"pairing".equals(status))){disconnect();return;}
        if(idleConnection())closeDiscovery();
    }
    // An authenticated socket needs neither Wi-Fi discovery nor USB probing
    // while waiting for a reply in the background. Resume on loss or foreground.
    private boolean idleConnection(){return !uiVisible&&live!=null&&!manual&&!working;}
    private synchronized void updatePowerMode(){
        boolean interactiveWifi=live!=null&&("wifi".equals(live.via)||"remote".equals(live.via)&&!ip.isEmpty());
        boolean saving=live!=null&&!savingScope.isEmpty()&&savingScope.equals(live.monitorScope);
        boolean enabled=foreground&&uiVisible&&!closed&&interactiveWifi&&!saving&&prefs.getBoolean("fast",true);
        try {
            if(enabled&&latencyLock==null){
                WifiManager manager=(WifiManager)app.getSystemService(Context.WIFI_SERVICE);
                if(manager==null)return;
                int kind=Build.VERSION.SDK_INT>=29?WifiManager.WIFI_MODE_FULL_LOW_LATENCY:WifiManager.WIFI_MODE_FULL_HIGH_PERF;
                latencyLock=manager.createWifiLock(kind,"UmiLink:interactive");
                latencyLock.setReferenceCounted(false);
            }
            if(latencyLock!=null&&enabled!=latencyLock.isHeld()){
                if(enabled)latencyLock.acquire();else latencyLock.release();
            }
        }catch(RuntimeException ignored){}
    }
    private synchronized void publish(){
        updatePowerMode();
        if(closed)return;
        JSONArray hosts=new JSONArray();JSONArray saved=new JSONArray();
        for(Host h:seen.values())if(now()-h.at<6500)
            hosts.put(obj("id",h.id,"name",h.name,"via",h.via,"ip",h.via.equals("usb")?"":h.address.getHostAddress(),
                "known",!known(h.id).isEmpty(),"pair",h.pair));
        for(String key:prefs.getAll().keySet())if(key.startsWith("pin.")){
            String id=key.substring(4);saved.put(obj("id",id,"name",prefs.getString("name."+id,"PC"),"remote",routes.enabled(id),"available",routes.available(id),"alias",nickname(id),"mode",prefs.getString("mode."+id,"auto"),"used",prefs.getLong("used."+id,0),"presence",checks.view(id)));
        }
        Session session=live;
        JSONObject packet=obj("kind","mobile","name",label,"ip",ip,"status",status,"selected",selected,"host",display,"alias",nickname(selected),
            "via",session!=null?session.via:joining,"connection",session!=null?session.connection:"","mode",mode,"hosts",hosts,"saved",saved,"code",code,"error",error,
            "confirmed",confirmLocal,"pcConfirmed",confirmedPC||pcApproved,"manual",manual,"invite",invitation==null?JSONObject.NULL:invitation.view(),"fast",prefs.getBoolean("fast",true),"voiceReady",voice,
            "remoteEnabled",routes.enabled(selected),"remoteAvailable",routes.available(selected),"remoteHint",routeNote,
            "stats",stats==null?JSONObject.NULL:stats);
        emit.accept(packet.toString());events.accept(packet);
    }
    private synchronized void fail(String message){status="error";error=message;publish();}
    private void feedback(String message){emit.accept(obj("kind","toast","message",message).toString());}
    void transmit(JSONObject msg){
        final Session s=live;
        String op=msg.optString("op");
        if(s==null||!"online".equals(status)){if(!"sync".equals(op)&&!"deliveryStatus".equals(op))emit.accept(obj("kind","error","rid",msg.optString("rid"),"message","PC chưa kết nối. Tin nhắn chưa được gửi.").toString());return;}
        final String rid=msg.optString("rid");
        s.delivery.sending(msg.optString("op"),msg.optString("action"),rid,now());
        writer.execute(()->{try{if(live!=s)throw new IOException();
            if(!msg.optString("image").isEmpty()&&!media.imageUpload(s,rid,msg.optString("image").length())){
                s.delivery.received("error",rid,false);return;
            }
            s.send(msg);}
            catch(DataBudget.Limit limit){s.delivery.received("error",rid,false);emit.accept(obj("kind","error","rid",rid,"message","Chưa gửi. "+DataBudget.STOP).toString());if(budget.paused())s.close();}
            catch(Exception e){
                s.close();
                if(!s.id.equals(selected))return;
                if("decision".equals(op)||"send".equals(op)||"steer".equals(op)){
                    emit.accept(obj("kind","deliveryState","state","checking","rid",rid,"ticket",msg.optString("ticket")).toString());
                }else if(!"deliveryStatus".equals(op)&&!"sync".equals(op)&&s==live){
                    emit.accept(obj("kind","error","op",op,"rid",rid,"message","Mất đường truyền. Hãy kiểm tra hội thoại trước khi gửi lại.").toString());
                }
            }});
    }
    // Do not relay retired controls even when paired with an older PC.
    private static boolean retired(String name){
        return name.startsWith("terminal")||name.startsWith("cast")||name.startsWith("screen")||"mirror".equals(name);
    }
    synchronized void action(JSONObject msg){
        String op=msg.optString("op"),id=msg.optString("id");
        if(retired(op))return;
        String intended=msg.optString("_pc");msg.remove("_pc");
        if(!intended.isEmpty()&&!intended.equals(selected)&&!"browseHosts".equals(op)){
            if(!msg.optString("rid").isEmpty())emit.accept(obj("kind","error","rid",msg.optString("rid"),"message","PC đã thay đổi. Yêu cầu chưa được gửi.").toString());
            return;
        }
        switch(op){
            case "browseHosts":
                browseUntil=uiVisible&&msg.optBoolean("value")?now()+90000:0;
                if(browsing()){
                    checks.start(msg.optBoolean("refresh"));
                    pool.execute(this::usbProbe);pool.execute(this::tick);
                }else{checks.stop();if("remote".equals(mode))closeDiscovery();}
                publish();return;
            case "checkHost":
                if(browsing()&&known(id).length()==64&&msg.optBoolean("confirmed")){
                    checks.request(id);pool.execute(this::tick);
                }
                return;
            case "presence":return;
            case "hostAlias":
                if(!uiVisible||!id.matches("[A-F0-9]{24}")||known(id).length()!=64)return;
                String alias=PcChoice.nickname(msg.optString("name"));
                if(alias==null){feedback("Tên chỉ dài tối đa 32 ký tự.");return;}
                prefs.edit().putString("alias."+id,alias).apply();publish();return;
            case "monitorRead":case "audioSet":case "monitorShot":monitor(msg,intended);return;
            case "setupInternet":case "monitorDesign":case "monitorDisplay":return;
            case "accessDecision":case "devicePolicy":return;
            case "accessChange":
                if(uiVisible&&same(live)&&!intended.isEmpty()&&intended.equals(live.id))transmit(msg);
                else emit.accept(obj("kind","error","rid",msg.optString("rid"),"message","Hãy mở lại quyền của PC đang kết nối.").toString());
                return;
            case "composerHints":case "deliveryStatus":if(uiVisible&&same(live)&&live.id.equals(intended))transmit(msg);return;
            case "steerQueued":case "turnMode":case "desktopMode":case "manageThreads":if(uiVisible&&same(live))transmit(msg);return;
            case "threadJobs":
                if(same(live)&&(uiVisible||"list".equals(msg.optString("action"))))transmit(msg);
                return;
            case "dataUsage":budget.status();return;
            case "dataCap":
                if(uiVisible){budget.configure(msg);retryAt=0;remoteRetry=0;pool.execute(this::tick);}
                return;
            case "mediaSettings":media.settings();return;
            case "mediaSetting":if(uiVisible)media.setting(msg);return;
            case "mediaOpen":case "photo":media.start(live,msg,"photo".equals(op));return;
            case "mediaClose":media.close(msg.optString("rid"));return;
            case "mediaStart":case "mediaPull":case "mediaStop":return;
            // Only this native layer may register keys, accept a challenge or sign it.
            case "powerPrepare":case "powerKey":case "powerConfirm":case "pairAck":case "routeSaved":case "remoteProof":return;
            case "dismissPower":if(powerRid.equals(msg.optString("rid")))clearChallenge();break;
            case "yogaStatus":
                if(uiVisible&&same(live)&&live.yogaBook&&live.id.equals(intended))
                    transmit(obj("op","yogaStatus","rid",msg.optString("rid")));
                else powerError(msg.optString("rid"),"Kết nối lại với PC đã liên kết Yoga Book.");
                return;
            case "powerRequest":requestPower(msg);break;
            case "powerCancel":clearChallenge();transmit(obj("op","powerCancel","rid",msg.optString("rid")));break;
            case "remoteAddress":
                if(!id.equals(selected)||known(id).length()!=64)break;
                try{
                    routes.manual(id,msg.optString("value"));resetRoute();
                    if(live==null){cancelConnections();status="reconnecting";error="";}
                    publish();pool.execute(this::tick);feedback("Đã lưu địa chỉ.");
                }catch(Exception e){feedback("Địa chỉ Internet không hợp lệ.");}
                break;
            case "fast":
                prefs.edit().putBoolean("fast",msg.optBoolean("value",true)).apply();publish();break;
            case "scan":
                if(live==null&&!manual&&!"pairing".equals(status)){
                    boolean refresh=remoteFailures>0||"remote".equals(joining);
                    if(working&&uiVisible&&known(selected).length()==64)cancelJoin();
                    if(!working){
                        status=selected.isEmpty()?"scanning":"reconnecting";error="";resetRoute();
                        if(useRemote()){localUntil=0;if(refresh)remoteFailures=1;}
                    }
                }
                pool.execute(this::tick);
                pool.execute(this::usbProbe);publish();break;
            case "invitation":
                if(!uiVisible||live!=null||identity==null)return;
                String address=wifiIp();
                if(address.isEmpty()){feedback("Hãy kết nối Wi-Fi cùng mạng với PC.");return;}
                try{
                    PairInvite next=new PairInvite(address,identity.kid);
                    cancelConnections();ip=address;selected="";display="";manual=true;manualUntil=next.deadline;
                    invitation=next;status="scanning";error="";
                    if(!useWifi()){mode="auto";prefs.edit().putString("mode",mode).apply();}
                    publish();
                }catch(Exception e){feedback("Không tạo được mã. Hãy thử lại.");}
                break;
            case "manual":
                cancelConnections();selected="";display="";manual=true;manualUntil=now()+120000;status="scanning";error="";publish();break;
            case "connect":
                if(!uiVisible||!id.matches("[A-F0-9]{24}"))return;
                boolean trusted=known(id).length()==64;
                if(!trusted&&!fresh(id+"wifi")&&!fresh(id+"usb")){feedback("PC không còn ở gần. Hãy quét lại.");return;}
                String fallback=trusted?prefs.getString("mode."+id,"auto"):mode;
                String nextMode=PcChoice.choose(msg.optString("via"),fallback,trusted,routes.available(id));
                if(nextMode==null){feedback("Máy tính này chưa có kết nối Internet đã xác thực.");return;}
                if(live!=null&&(live.countdown||confirming!=null)){feedback("Kết thúc thao tác nguồn trước khi đổi PC.");return;}
                if(live!=null&&selected.equals(id)&&mode.equals(nextMode)){publish();return;}
                cancelConnections();browseUntil=0;manual=false;selected=id;mode=nextMode;status="connecting";startedAt=now();error="";resetRoute();
                if("remote".equals(mode))closeDiscovery();
                display=prefs.getString("name."+id,"PC");
                if(!trusted)for(Host h:seen.values())if(h.id.equals(id))display=h.name;
                publish();pool.execute(this::tick);pool.execute(this::usbProbe);break;
            case "match":
                if(uiVisible&&"pairing".equals(status)&&!confirmLocal&&code.equals(msg.optString("code"))){
                    final Session pending=handshaking;final String pinCode=code;
                    if(pending==null)return;
                    confirmLocal=true;
                    if(needPairAck)writer.execute(()->{
                        try{if(pending==handshaking&&pending.gen==generation)pending.send(obj("op","pairAck","code",pinCode));}
                        catch(Exception e){pending.close();}
                    });
                    commitIfReady();publish();
                }
                break;
            case "mode":
                String value=msg.optString("value");
                if(!PcChoice.valid(value))return;
                if("remote".equals(value)&&!routes.available(selected)){feedback("Bật Internet trên PC rồi kết nối qua USB hoặc Wi-Fi một lần.");return;}
                mode=value;
                SharedPreferences.Editor choice=prefs.edit();
                if(known(selected).length()==64)choice.putString("mode."+selected,mode);
                else choice.putString("mode",mode);
                choice.apply();resetRoute();
                if(!selected.isEmpty()&&(working||live==null||!mode.equals("auto")&&!mode.equals(live.via))){
                    cancelConnections();status="reconnecting";error="";startedAt=now();
                }
                if("remote".equals(mode))closeDiscovery();
                publish();pool.execute(this::tick);pool.execute(this::usbProbe);break;
            case "forget":
                if(!id.matches("[A-F0-9]{24}"))return;
                checks.forget(id);routes.forget(id);
                prefs.edit().remove("pin."+id).remove("name."+id).remove("mode."+id).remove("alias."+id).remove("used."+id).apply();
                if(id.equals(selected))disconnect();else{if(id.equals(prefs.getString("last","")))prefs.edit().remove("last").apply();publish();}
                break;
            case "disconnect":disconnect();break;
            case "ready":publish();break;
            default:transmit(msg);
        }
    }
    private void disconnect(){
        cancelConnections();manual=false;selected="";display="";status="scanning";error="";
        mode="auto";
        resetRoute();prefs.edit().remove("last").putString("mode",mode).apply();publish();
    }
    private void cancelJoin(){
        Reconnect.Attempt old=attempt;attempt=null;
        if(old!=null){
            Runnable abort=old.cancel();
            if(abort!=null)pool.execute(abort);
        }
        if(connecting!=null){connecting.cancel(true);connecting=null;}
        Session pending=handshaking;handshaking=null;
        if(pending!=null)pool.execute(pending::close);
        working=false;joining="";expected="";
        confirmLocal=false;confirmedPC=false;pcApproved=false;needPairAck=false;
    }
    private synchronized void cancelConnections(){
        checks.stop();browseUntil=0;
        media.clear(true);
        generation++;cancelJoin();clearChallenge();invitation=null;manual=false;
        Session s=live;live=null;if(s!=null)pool.execute(s::close);
        code="";stats=null;updatePowerMode();
    }
    private static String wifiIp(){
        try{
            for(NetworkInterface n:Collections.list(NetworkInterface.getNetworkInterfaces())){
                if(!n.isUp()||!n.getName().startsWith("wlan"))continue;
                for(InetAddress a:Collections.list(n.getInetAddresses()))if(a instanceof Inet4Address&&a.isSiteLocalAddress())return a.getHostAddress();
            }
        }catch(Exception ignored){}
        return "";
    }
    private void discover(){
        while(!closed){
            if(!discoverable()){nap(500);continue;}
            WifiManager.MulticastLock lock=null;
            try(DatagramSocket udp=new DatagramSocket(null)){
                WifiManager manager=(WifiManager)app.getSystemService(Context.WIFI_SERVICE);
                if(manager!=null){lock=manager.createMulticastLock("umi.discovery");lock.setReferenceCounted(false);lock.acquire();multicast=lock;}
                udp.setReuseAddress(true);udp.setBroadcast(true);udp.bind(new InetSocketAddress(BEACON));udp.setSoTimeout(1700);
                discovery=udp;
                while(!closed&&discoverable()){
                    DatagramPacket packet=new DatagramPacket(new byte[480],480);
                    try{udp.receive(packet);}catch(SocketTimeoutException timeout){continue;}
                    if(!(packet.getAddress() instanceof Inet4Address)||!packet.getAddress().isSiteLocalAddress())continue;
                    String[] parts=new String(packet.getData(),0,packet.getLength(),StandardCharsets.US_ASCII).split("\\|");
                    if(parts.length==3&&"UML2".equals(parts[0])&&"FIND".equals(parts[1])){
                        PairInvite offer=invitation;
                        if(offer!=null&&offer.valid(ip)&&uiVisible&&listener!=null&&manual&&!working)
                            try{offer.reply(udp,packet,parts);}catch(Exception ignored){}
                        continue;
                    }
                    if(parts.length!=5||!"UML1".equals(parts[0])||!parts[1].matches("[A-F0-9]{24}")||!parts[2].matches("[a-f0-9]{24}"))continue;
                    try {
                        String name=new String(Base64.decode(parts[3],Base64.NO_WRAP),StandardCharsets.UTF_8);
                        if(name.length()>64||name.isEmpty())continue;
                        if(!known(parts[1]).isEmpty())name=prefs.getString("name."+parts[1],name);
                        Host h=new Host(parts[1],name,"wifi",packet.getAddress(),packet.getPort(),parts[2],"1".equals(parts[4]));
                        remember(h);
                        if(shouldJoin(h))join(h);
                    }catch(IllegalArgumentException ignored){}
                }
            }catch(Exception ignored){nap(650);}
            finally {discovery=null;if(lock!=null&&lock.isHeld())try{lock.release();}catch(Exception ignored){}multicast=null;}
        }
    }
    private void remember(Host h){
        if(seen.size()>36&&!seen.containsKey(h.id+h.via))return;
        Host old=seen.put(h.id+h.via,h);
        if(old==null||old.pair!=h.pair||!old.name.equals(h.name)||!old.address.equals(h.address))publish();
    }
    private synchronized boolean shouldJoin(Host h){
        return foreground&&canDialLocal()&&(!working||waitingForRemote())&&!manual&&selected.equals(h.id)&&useWifi()
            &&!budget.paused()&&!status.equals("error")&&now()>=retryAt&&!("auto".equals(mode)&&fresh(selected+"usb"));
    }
    private void sendWifiJoin(Host h){
        // Status checks must not overwrite the address expected by a normal dial.
        DatagramSocket udp=discovery;
        if(udp==null||listener==null)return;
        try{
            byte[] payload=("UML1|JOIN|"+h.nonce).getBytes(StandardCharsets.US_ASCII);
            udp.send(new DatagramPacket(payload,payload.length,h.address,h.port));
        }catch(IOException ignored){}
    }
    private void join(Host h){
        if(discovery==null||listener==null)return;
        expected=h.address.getHostAddress();
        sendWifiJoin(h);
    }
    private boolean wifiListening(){
        return foreground&&!closed&&!ip.isEmpty()&&(browsing()||manual||!selected.isEmpty()&&canDialLocal()&&useWifi());
    }
    private synchronized boolean admit(Socket tcp){
        if(!tcp.getInetAddress().isSiteLocalAddress())return false;
        boolean regular=manual||!selected.isEmpty()&&useWifi()&&canDialLocal()&&tcp.getInetAddress().getHostAddress().equals(expected);
        if(regular&&begin(tcp,"wifi",selected))return true;
        return browsing()&&checks.accept(tcp,identity);
    }
    private void acceptLoop(){
        while(!closed){
            if(!wifiListening()){nap(180);continue;}
            String bound=ip;
            try(ServerSocket ss=new ServerSocket()){
                ss.setReuseAddress(true);ss.bind(new InetSocketAddress(InetAddress.getByName(bound),PHONE),4);ss.setSoTimeout(850);listener=ss;
                while(wifiListening()&&ip.equals(bound)){
                    Socket tcp;
                    try{tcp=ss.accept();}catch(SocketTimeoutException ignored){continue;}
                    if(!admit(tcp))tcp.close();
                }
            }catch(Exception ignored){nap(450);}
            finally{listener=null;}
        }
    }
    private boolean fresh(String key){Host h=seen.get(key);return h!=null&&now()-h.at<5200;}
    private void usbProbe(){
        if(!foreground||closed||identity==null||idleConnection()||!browsing()&&("wifi".equals(mode)||"remote".equals(mode))||(working&&!waitingForRemote()&&!browsing())||(live!=null&&"usb".equals(live.via)))return;
        try(Socket tcp=new Socket()){
            tcp.connect(new InetSocketAddress("127.0.0.1",USB),800);
            Session s=new Session(identity,tcp,"usb",generation,"",budget);
            try{
                s.send(obj("op","probe"));JSONObject offer=s.readSmall();
                if(!"offer".equals(offer.optString("kind"))||!s.id.equals(offer.optString("id")))return;
                remember(new Host(s.id,offer.optString("name","PC"),"usb",tcp.getInetAddress(),USB,"",offer.optBoolean("pair")));
                synchronized(this){
                    if(browsing()&&checks.usb(s,offer.optBoolean("trusted")))publish();
                    if(waitingForRemote()&&selected.equals(s.id)&&known(s.id).equals(s.pin))begin(null,"usb",s.id);
                }
            }finally{s.close();}
        }catch(Exception ignored){}
        if(!closed)tick();
    }
    private void retryRemote(String note){
        remoteFailures=Math.min(7,remoteFailures+1);
        remoteRetry=now()+Reconnect.backoff(remoteFailures,uiVisible);
        routeNote=note;
    }
    private void recover(){
        long time=now(),revision=budget.routeRevision();
        boolean changed=revision!=routeRevision;routeRevision=revision;
        if(manual||selected.isEmpty()||"error".equals(status)||"pairing".equals(status))return;
        if(changed&&useRemote()){
            if(live!=null&&"remote".equals(live.via))live.pulse.changed(time);
            if(live==null){
                if(working&&"remote".equals(joining))cancelJoin();
                if(!working){
                    resetRoute();localUntil=0;status="reconnecting";
                    if(budget.offline())routeNote="Đang chờ điện thoại có mạng…";
                    publish();
                }
            }
        }
        if(live!=null&&!"usb".equals(live.via)&&live.pulse.stale(time)){
            boolean remote="remote".equals(live.via);
            cancelConnections();resetRoute();status="reconnecting";
            if(remote)localUntil=0;
            routeNote="PC chưa phản hồi. Đang kết nối lại…";publish();
        }
        if(working&&attempt!=null&&attempt.expired(time)&&known(selected).length()==64){
            boolean remote="remote".equals(joining);
            cancelJoin();retryAt=time+700;
            if(live==null){
                status="reconnecting";
                if(remote)retryRemote("PC chưa phản hồi qua Internet. Đang thử lại…");
                publish();
            }
        }
    }
    private synchronized void tick(){
        if(!foreground||closed||identity==null)return;
        try{
            budget.tick();
            boolean paused=budget.paused();
            if(paused&&working&&!"usb".equals(joining)&&!manual&&!"pairing".equals(status))cancelJoin();
            if(paused&&live!=null&&!"usb".equals(live.via)){
                cancelConnections();status="reconnecting";routeNote=DataBudget.STOP;publish();
            }
            if(!paused&&DataBudget.STOP.equals(routeNote)){routeNote="";resetRoute();publish();}
            if(!paused||live!=null)recover();
            if(idleConnection())return;
            boolean dirty=false;
            String current=wifiIp();if(!current.equals(ip)){ip=current;dirty=true;}
            for(Map.Entry<String,Host> e:seen.entrySet())if(now()-e.getValue().at>6200 && seen.remove(e.getKey(),e.getValue()))dirty=true;
            if(manual&&(now()>manualUntil||invitation!=null&&!invitation.valid(current))){
                boolean qr=invitation!=null;
                cancelConnections();status="scanning";error=qr?"Mã ghép đã hết hạn hoặc Wi-Fi đã đổi. Tạo mã mới để tiếp tục.":"Đã hết thời gian nhận kết nối bằng IP.";dirty=true;
            }
            if(browsing()&&!manual){
                dirty|=checks.tick(identity,seen,live==null?"":live.id,live==null&&!"error".equals(status)?selected:"",
                    listener!=null&&discovery!=null,this::sendWifiJoin);
            }else checks.stop();
            if(dirty)publish();
            if(confirming!=null&&now()>powerDeadline)powerError(powerRid,"Xác nhận đã hết hạn.");
            if(manual||selected.isEmpty()||working||"error".equals(status)||now()<retryAt||confirming!=null||live!=null&&live.countdown)return;
            if(!paused&&live==null&&!useRemote()&&"connecting".equals(status)&&now()-startedAt>16000){
                fail("Không liên lạc được với PC. Kiểm tra ứng dụng trên máy tính hoặc thử đường truyền khác.");return;
            }
            if(!"wifi".equals(mode)&&!"remote".equals(mode)&&fresh(selected+"usb")&&(live==null||!"usb".equals(live.via))){
                if(live!=null&&!known(selected).isEmpty()&&!"auto".equals(mode)&&!"usb".equals(mode))return;
                begin(null,"usb",selected);return;
            }
            if(paused){
                if(live==null&&!"usb".equals(mode)&&!DataBudget.STOP.equals(routeNote)){routeNote=DataBudget.STOP;status="reconnecting";publish();}
                return;
            }
            Host h=seen.get(selected+"wifi");
            if(h!=null&&shouldJoin(h))join(h);
            if(live==null&&useRemote()&&now()>=remoteRetry&&("remote".equals(mode)||now()>=localUntil)){
                if(budget.offline()){
                    String note="Đang chờ điện thoại có mạng…";
                    if(!note.equals(routeNote)){routeNote=note;publish();}
                    return;
                }
                begin(null,"remote",selected);
            }
        }catch(Exception ignored){}
    }
    private synchronized boolean begin(Socket incoming,String via,String target){
        if(!foreground||closed||!"usb".equals(via)&&budget.paused()||"error".equals(status)||(!manual&&target.isEmpty()))return false;
        if(working){
            // A local route may arrive during DNS lookup. Give it priority and
            // verify the saved PC fingerprint in the incoming TLS handshake.
            if(!waitingForRemote()||"remote".equals(via)||!target.equals(selected))return false;
            cancelJoin();generation++;localUntil=now()+3200;
        }
        if("wifi".equals(via)&&!manual&&!useWifi())return false;
        if(live!=null&&(live.via.equals(via)||live.delivery.waiting(now())||!("usb".equals(via)||"wifi".equals(via)&&canDialLocal())))return false;
        if(manual&&(!uiVisible||now()>=manualUntil))return false;
        working=true;joining=via;int gen=generation;
        if(live==null){status="remote".equals(via)?"reconnecting":"connecting";startedAt=now();error="";publish();}
        Reconnect.Attempt ticket=attempt=new Reconnect.Attempt(now(),"remote".equals(via));
        try{
            if(incoming!=null)ticket.watch(()->closeSocket(incoming));
            connecting=connections.submit(()->handshake(incoming,via,target,gen,ticket));
            return true;
        }catch(RejectedExecutionException|InterruptedIOException busy){
            cancelJoin();retryAt=now()+1200;
            return false;
        }
    }
    private static void closeSocket(Socket s){try{s.close();}catch(IOException ignored){}}
    private Socket dial(Socket incoming,String via,String target,int gen,Reconnect.Attempt ticket)throws Exception{
        if(ticket.stopped())throw new InterruptedIOException();
        if(incoming!=null)return incoming;
        if("remote".equals(via)){
            String server=routes.resolve(target,known(target),identity.kid,remoteFailures>0,false,ticket);
            if(closed||gen!=generation||ticket.stopped())throw new IOException();
            budget.connection(false);
            return RemoteSocket.open(server,ticket);
        }
        Socket tcp=new Socket();
        try{tcp.connect(new InetSocketAddress("127.0.0.1",USB),1000);return tcp;}
        catch(Exception e){tcp.close();throw e;}
    }
    private static String remoteProblem(Exception error){
        // Only fixed messages may reach the UI. Exceptions can contain the hostname.
        if(error instanceof UnknownHostException)return "Đang chờ tên miền Internet của PC…";
        if(error instanceof java.security.cert.CertificateException||error instanceof javax.net.ssl.SSLHandshakeException)
            return "Chưa xác minh được kết nối. Kiểm tra ngày giờ và PC đã ghép.";
        if(error instanceof SocketTimeoutException)return "PC chưa phản hồi qua Internet.";
        return "Đang tìm lại PC qua Internet…";
    }
    private void handshake(Socket incoming,String via,String target,int gen,Reconnect.Attempt ticket){
        Session s=null;
        String failure="Đang tìm lại PC qua Internet…";
        boolean remote="remote".equals(via);
        PairInvite offer="wifi".equals(via)?invitation:null;
        try(Socket tcp=dial(incoming,via,target,gen,ticket)){
            ticket.watch(()->closeSocket(tcp));
            String expectedPin=known(target);
            if(gen!=generation||remote&&expectedPin.length()!=64)return;
            s=new Session(identity,tcp,via,gen,expectedPin,budget);
            synchronized(this){
                if(gen!=generation||ticket!=attempt||!foreground)return;
                if(!target.isEmpty()&&!target.equals(s.id))throw new SecurityException("Máy tính đã thay đổi danh tính.");
                String pin=known(s.id);
                if(!pin.isEmpty()&&!pin.equals(s.pin))throw new SecurityException("Chứng chỉ PC không khớp. Kết nối đã bị chặn.");
                if(offer!=null&&(offer!=invitation||!offer.valid(ip)||!uiVisible))return;
                // A send can start while TLS is negotiating. Do not ask the
                // host to replace its current wire until that send settles.
                if(live!=null&&(confirming!=null||live.countdown||live.delivery.waiting(now())))return;
                handshaking=s;selected=s.id;manual=false;confirmLocal=!pin.isEmpty();confirmedPC=false;pcApproved=false;needPairAck=false;
            }
            s.send(obj("op","connect","host",s.id,"name",label,"controls",true,"monitor",true,"screenshot",true,"boundInternet",true,"pairAck",true,"invite",offer==null?"":offer.token));
            boolean proven=false;
            s.tls.setSoTimeout(remote?12500:100000);
            while(!closed&&gen==generation&&!ticket.stopped()){
                byte[] bytes=s.readBytes();
                if(bytes[0]==0x55&&bytes[1]==0x4c)continue;
                if(bytes[0]==0x55&&bytes[1]==0x4d){if(s==live)media.bytes(s,bytes);continue;}
                JSONObject msg=new JSONObject(new String(bytes,StandardCharsets.UTF_8));String kind=msg.optString("kind");
                if("remoteProof".equals(kind)){
                    if(!remote||s!=handshaking||proven||gen!=generation)throw new IOException();
                    s.send(routes.prove(s,identity.kid,msg.getString("nonce")));proven=true;continue;
                }
                if("ping".equals(kind)){s.send(obj("op","pong","id",msg.getLong("id")));continue;}
                synchronized(this){
                    if(gen!=generation||(s!=live&&s!=handshaking))break;
                    if("rejected".equals(kind)){throw new SecurityException(msg.optString("message","PC từ chối kết nối."));}
                    if(remote&&"verify".equals(kind))throw new SecurityException("Chỉ ghép thiết bị qua USB hoặc Wi-Fi.");
                    if("verify".equals(kind)&&s==handshaking){
                        if(!uiVisible)throw new SecurityException("Mở ứng dụng để ghép thiết bị.");
                        invitation=null;needPairAck=msg.optBoolean("both");display=msg.optString("name","PC");code=identity.code(s.pin);status="pairing";confirmLocal=false;publish();
                    }else if("pcReady".equals(kind)&&s==handshaking&&needPairAck){
                        pcApproved=true;publish();
                    }else if("welcome".equals(kind)&&s==handshaking){
                        if(remote&&!proven)throw new SecurityException("Cập nhật Umi Link trên PC và kết nối lại qua USB hoặc Wi-Fi.");
                        if(!s.id.equals(msg.optString("id")))throw new SecurityException("Danh tính máy chủ không khớp.");
                        invitation=null;display=msg.optString("name","PC");confirmedPC=true;
                        if(!confirmLocal){code=identity.code(s.pin);status="pairing";}
                        s.tls.setSoTimeout(12000);
                        commitIfReady();publish();
                    }else if(s==live){
                        if(retired(kind))continue;
                        if(msg.has("rid"))s.delivery.received(kind,msg.optString("rid"),msg.optBoolean("steering"));
                        if("mediaInfo".equals(kind)||"mediaError".equals(kind)||"threadPhoto".equals(kind)||
                            "error".equals(kind)&&media.owns(msg.optString("rid"))){media.packet(s,msg);continue;}
                        if(kind.startsWith("media"))continue;
                        // Only native Android code may produce local device, navigation or release state.
                        if("phoneBattery".equals(kind)||"monitorVisibility".equals(kind)||"storage".equals(kind)||"appUpdate".equals(kind)||"deviceStatus".equals(kind)||"mobile".equals(kind)||"back".equals(kind)||
                            "dataUsage".equals(kind)||"alertSettings".equals(kind)||"focusReply".equals(kind)||"focusJobs".equals(kind)||"focusFinished".equals(kind)||
                            "turnAlert".equals(kind)||"showUpdates".equals(kind)||"dictated".equals(kind)||"photo".equals(kind))continue;
                        if("routeConfig".equals(kind)){
                            if(!remote){
                                try{
                                    routes.configure(s.id,msg);
                                    if(msg.optBoolean("receipt")&&msg.optBoolean("enabled"))transmit(routes.receipt(s,identity.kid));
                                    routeNote="";
                                }
                                catch(Exception e){routeNote="Chưa lưu được cấu hình Internet.";}
                                publish();
                            }
                            continue;
                        }
                        if("monitorSample".equals(kind)||"monitorMusic".equals(kind)||"monitorError".equals(kind)||"monitorShotResult".equals(kind)){
                            if(monitorForeground&&uiVisible&&s.monitorScope.equals(msg.optString("scope"))){
                                msg.put("host",s.id);emit.accept(msg.toString());
                            }
                            continue;
                        }
                        if("controls".equals(kind))controls(s,msg);
                        if("powerChallenge".equals(kind)){
                            if(s==confirming&&now()<powerDeadline&&powerRid.equals(msg.optString("rid"))&&powerAction.equals(msg.optString("action")))
                                authenticate.accept(s,msg);
                            continue;
                        }
                        if("powerError".equals(kind)&&powerRid.equals(msg.optString("rid")))clearChallenge();
                        if("yogaState".equals(kind)){
                            if(!s.yogaBook)continue;
                            msg.put("host",s.id);
                        }
                        if("stats".equals(kind)){stats=msg.optJSONObject("link");}
                        boolean jobEvent="threadJob".equals(kind)||"threadJobs".equals(kind)||"controls".equals(kind);
                        if(jobEvent||"state".equals(kind)||"accessResult".equals(kind))msg.put("host",s.id);
                        emit.accept(msg.toString());
                        if("state".equals(kind)||jobEvent)events.accept(msg);
                    }
                }
            }
        }catch(SecurityException e){synchronized(this){if(gen==generation&&ticket==attempt&&live==null){if(!remote)prefs.edit().remove("last").apply();fail(e.getMessage());}}}
        catch(Exception e){
            if(remote)failure=remoteProblem(e);
            synchronized(this){
                if(gen==generation&&ticket==attempt&&live==null&&"pairing".equals(status))fail("Phiên ghép đôi đã hết hạn. Vui lòng thử lại.");
            }
        }finally{
            synchronized(this){
                if(gen==generation&&(ticket==attempt||s!=null&&live==s)){
                    boolean wasOnline=s!=null&&live==s;
                    if(offer!=null&&invitation==offer){
                        if(offer.valid(ip)&&uiVisible&&!"error".equals(status)){manual=true;selected="";status="scanning";display="";}
                        else{invitation=null;manual=false;}
                    }
                    if(wasOnline){
                        media.clear(true);live=null;stats=null;clearChallenge();resetRoute();
                        if(remote)localUntil=0;
                        status="reconnecting";error="";
                    }else{
                        handshaking=null;attempt=null;connecting=null;working=false;joining="";retryAt=now()+(remote?0:1000);
                        if(remote)retryRemote(failure);
                    }
                    if(live==null&&!working&&!status.equals("error"))status=manual?"scanning":known(selected).isEmpty()?"connecting":"reconnecting";
                    if("usb".equals(via)&&live==null)seen.remove(selected+"usb");
                    publish();
                }
            }
            if(s!=null)s.close();
        }
    }
    private synchronized void commitIfReady(){
        Session s=handshaking;
        if(s==null||!confirmedPC||!confirmLocal)return;
        prefs.edit().putString("pin."+s.id,s.pin).putString("name."+s.id,display).putString("last",s.id).putString("mode."+s.id,mode).putLong("used."+s.id,System.currentTimeMillis()).apply();
        resetRoute();clearChallenge();attempt=null;connecting=null;
        s.pulse.frame(now());
        Session old=live;if(old!=null&&old!=s)media.clear(true);live=s;handshaking=null;working=false;stats=null;error="";status="online";code="";joining="";
        if(old!=null&&old!=live){pool.execute(old::close);}
        transmit(obj("op","sync"));
    }
    private static void nap(long ms){try{Thread.sleep(ms);}catch(InterruptedException ignored){}}
    private void closeDiscovery(){
        DatagramSocket udp=discovery;if(udp!=null)udp.close();
        ServerSocket ss=listener;if(ss!=null)try{ss.close();}catch(IOException ignored){}
    }
    synchronized void close(){
        closed=true;foreground=false;cancelConnections();closeDiscovery();checks.close();budget.close();connections.shutdownNow();pool.shutdown();writer.shutdownNow();
    }
}
