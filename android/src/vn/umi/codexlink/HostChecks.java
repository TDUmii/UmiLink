package vn.umi.codexlink;

import android.content.SharedPreferences;
import org.json.JSONObject;
import java.io.IOException;
import java.net.InetAddress;
import java.net.Socket;
import java.util.*;
import java.util.concurrent.*;
import java.util.function.Consumer;

// Only active while the host picker is in the foreground. Kept separate from
// Link's writer pool: a slow Internet probe must never delay the current chat.
// Public methods are called while holding the Link monitor.
final class HostChecks {
    private final Link link;
    private final SharedPreferences prefs;
    private final RemoteRoutes routes;
    private final DataBudget budget;
    private final ThreadPoolExecutor workers=new ThreadPoolExecutor(2,2,12,TimeUnit.SECONDS,
        new ArrayBlockingQueue<Runnable>(32),r->{Thread t=new Thread(r,"Umi PC status");t.setDaemon(true);return t;});
    private final Map<String,Target> targets=new LinkedHashMap<>();
    private boolean open;
    private long started,network=-1;

    private static final class Target {
        final String id,pin;
        String state="checking",verified="";
        long verifiedAt,wifiAt,remoteAt,waitingUntil,manualFailed;
        InetAddress waiting;
        boolean manual;
        Attempt running;
        Target(String id,String pin){this.id=id;this.pin=pin;}
        void stop(){
            waiting=null;waitingUntil=0;manual=false;
            Attempt active=running;running=null;
            if(active!=null)active.cancel();
        }
        boolean set(String state,String via,long at){
            boolean changed=!this.state.equals(state)||!verified.equals(via);
            this.state=state;verified=via;verifiedAt=at;
            return changed;
        }
    }
    private static final class Attempt {
        final String via;
        final boolean automatic;
        final long deadline;
        volatile Socket transport;
        volatile boolean cancelled;
        Future<?> job;
        Attempt(String via,boolean automatic,long now){
            this.via=via;this.automatic=automatic;
            deadline=now+("remote".equals(via)?26000:8000);
        }
        void cancel(){
            cancelled=true;
            if(job!=null)job.cancel(true);
            Socket s=transport;if(s!=null)try{s.close();}catch(IOException ignored){}
        }
    }
    HostChecks(Link link,SharedPreferences prefs,RemoteRoutes routes,DataBudget budget){
        this.link=link;this.prefs=prefs;this.routes=routes;this.budget=budget;
        workers.allowCoreThreadTimeOut(true);
    }
    private boolean refreshNetwork(){
        long current=budget.networkRevision();
        if(current==network)return false;
        network=current;
        for(Target t:targets.values()){
            if("usb".equals(t.verified))continue;
            t.stop();
            t.remoteAt=t.wifiAt=t.manualFailed=0;
            t.set("checking","",0);
        }
        workers.purge();
        return true;
    }
    void start(boolean refresh){
        refreshNetwork();
        long now=Link.now();
        if(!open||refresh)started=now;
        open=true;
        for(String key:prefs.getAll().keySet()){
            if(!key.startsWith("pin."))continue;
            String id=key.substring(4),pin=prefs.getString(key,"");
            if(!id.matches("[A-F0-9]{24}")||!pin.matches("[A-F0-9]{64}")||!pin.startsWith(id))continue;
            Target t=targets.get(id);
            if(t==null||!t.pin.equals(pin)){
                if(t!=null)t.stop();
                targets.put(id,t=new Target(id,pin));
            }
            if(refresh&&t.running==null&&now-Math.max(t.wifiAt,t.remoteAt)>4500){
                t.wifiAt=0;t.remoteAt=0;t.set("checking","",0);
            }
        }
    }
    void request(String id){
        Target t=targets.get(id);
        if(!open||t==null||t.running!=null||!routes.available(id)||budget.paused())return;
        if(t.remoteAt!=0&&Link.now()-t.remoteAt<5000)return;
        t.manual=true;t.manualFailed=0;
    }
    void forget(String id){Target t=targets.remove(id);if(t!=null)t.stop();}
    void stop(){
        if(!open)return;
        open=false;
        for(Target t:targets.values())t.stop();
        workers.purge();
    }
    void close(){stop();targets.clear();workers.shutdownNow();}
    JSONObject view(String id){
        Target t=targets.get(id);
        if(!open||t==null)return null;
        return Link.obj("state",t.state,"via",t.verified);
    }
    boolean usb(Link.Session s,boolean paired){
        Target t=targets.get(s.id);
        if(!open||t==null||!paired||!t.pin.equals(s.pin))return false;
        t.stop();
        return t.set("online","usb",Link.now());
    }
    boolean accept(Socket incoming,Identity identity){
        if(!open||identity==null)return false;
        for(Target t:targets.values()){
            if(t.waiting!=null&&t.waiting.equals(incoming.getInetAddress())&&Link.now()<t.waitingUntil&&t.running==null){
                t.waiting=null;
                return launch(t,identity,incoming,false);
            }
        }
        return false;
    }
    boolean tick(Identity identity,Map<String,Link.Host> seen,String connected,String joining,boolean listening,Consumer<Link.Host> join){
        if(!open||identity==null)return false;
        boolean dirty=refreshNetwork();
        long now=Link.now();
        for(Target t:targets.values()){
            if(connected.equals(t.id)){
                t.stop();
                dirty|=t.set("checking","",0);t.wifiAt=t.remoteAt=0;
                continue;
            }
            if(t.running!=null){
                if(now<t.running.deadline&&!(t.running.automatic&&budget.metered())&&!budget.paused())continue;
                t.stop();
            }
            Link.Host local=seen.get(t.id+"wifi");
            boolean nearby=local!=null&&now-local.at<5200;
            if("usb".equals(t.verified)&&now-t.verifiedAt<5900)continue;
            if(budget.paused()){
                t.stop();dirty|=t.set("budget","",0);
                continue;
            }
            if(joining.equals(t.id)){
                t.stop();
                dirty|=t.set(now-started<5000?"checking":nearby?"nearby":"unreachable","",0);continue;
            }
            if("wifi".equals(t.verified)&&nearby&&now-t.verifiedAt<20000)continue;
            if("remote".equals(t.verified)&&now-t.verifiedAt<55000&&!t.manual&&
                (!nearby||!listening||t.wifiAt!=0&&now-t.wifiAt<20000))continue;
            if(t.waiting!=null&&t.waitingUntil<=now)t.waiting=null;
            if(t.waiting!=null)continue;
            // A LAN beacon is only a hint. Ask for the usual reverse TCP
            // connection, then verify the complete pinned certificate over TLS.
            if(nearby&&listening&&!budget.paused()&&!t.manual&&(t.wifiAt==0||now-t.wifiAt>=20000)){
                boolean busy=false;
                for(Target other:targets.values())if(local.address.equals(other.waiting)){busy=true;break;}
                if(!busy){
                    t.waiting=local.address;t.waitingUntil=now+3200;t.wifiAt=now;
                    dirty|=t.set("checking","",0);join.accept(local);continue;
                }
            }
            if(now-started<1900&&!t.manual){dirty|=t.set("checking","",0);continue;}
            if(routes.available(t.id)){
                if(!t.manual&&budget.metered()){
                    dirty|=t.set(t.manualFailed>0&&now-t.manualFailed<5000?"unreachable":"metered","",0);continue;
                }
                if(t.manual||t.remoteAt==0||now-t.remoteAt>=55000){
                    boolean automatic=!t.manual;t.manual=false;t.remoteAt=now;
                    dirty|=t.set("checking","",0);
                    if(launch(t,identity,null,automatic))continue;
                }
            }
            dirty|=t.set(nearby?"nearby":"unreachable","",0);
        }
        return dirty;
    }
    private boolean launch(Target t,Identity identity,Socket incoming,boolean automatic){
        Attempt a=new Attempt(incoming==null?"remote":"wifi",automatic,Link.now());
        a.transport=incoming;t.running=a;
        try{
            a.job=workers.submit(()->verify(t,identity,a));
            return true;
        }catch(RejectedExecutionException full){t.running=null;a.cancel();return false;}
    }
    private void verify(Target t,Identity identity,Attempt a){
        boolean ok=false;
        boolean remote="remote".equals(a.via);
        try{
            if(a.cancelled)return;
            if(remote){
                if(!routes.available(t.id)||a.automatic&&budget.metered()||budget.paused())return;
                String host=routes.resolve(t.id,t.pin,identity.kid,true,a.automatic);
                if(a.cancelled)return;
                budget.connection(a.automatic);
                a.transport=RemoteSocket.open(host);
            }
            try(Socket tcp=a.transport){
                if(a.cancelled)return;
                Link.Session s=new Link.Session(identity,tcp,a.via,-1,t.pin,budget);
                try{
                    if(a.cancelled||!t.pin.equals(s.pin)||!t.id.equals(s.id))return;
                    s.tls.setSoTimeout(remote?6500:3000);
                    String rid=UUID.randomUUID().toString();
                    s.send(Link.obj("op","presence","host",t.id,"rid",rid,"boundInternet",true));
                    JSONObject reply=s.readSmall();
                    if(remote){
                        if(a.cancelled||!"remoteProof".equals(reply.optString("kind")))return;
                        s.send(routes.prove(s,identity.kid,reply.getString("nonce")));
                        reply=s.readSmall();
                    }
                    ok="presence".equals(reply.optString("kind"))&&rid.equals(reply.optString("rid"))&&t.id.equals(reply.optString("id"));
                }finally{s.close();}
            }
        }catch(Exception ignored){
            // Never expose a private remote hostname or a certificate error to the WebView.
        }finally{
            synchronized(link){
                if(open&&!a.cancelled&&t.running==a&&network==budget.networkRevision()&&targets.get(t.id)==t&&t.pin.equals(prefs.getString("pin."+t.id,""))){
                    t.running=null;
                    if(ok&&(!remote||routes.available(t.id)))t.set("online",a.via,Link.now());
                    else{
                        if(remote&&!a.automatic)t.manualFailed=Link.now();
                        t.set(remote?"unreachable":"nearby","",0);
                    }
                    link.checksChanged();
                }
            }
        }
    }
}
