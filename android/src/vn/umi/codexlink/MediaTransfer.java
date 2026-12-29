package vn.umi.codexlink;

import android.content.Context;
import android.content.SharedPreferences;
import android.graphics.BitmapFactory;
import android.net.ConnectivityManager;
import android.net.Network;
import android.net.NetworkCapabilities;
import android.util.Base64;
import android.webkit.WebResourceResponse;
import java.io.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.function.Consumer;
import java.util.function.Predicate;
import org.json.JSONObject;

// Owned by Link, not by the background notification service. Every transfer
// and every local resource is bound to one foreground view and one TLS session.
final class MediaTransfer {
    private final Context app;
    private final SharedPreferences prefs;
    private final ConnectivityManager manager;
    private final Consumer<String> emit;
    private final Predicate<Link.Session> interactive;
    private final ExecutorService writer;
    private final ScheduledExecutorService pool;
    private static final String IMAGE="allowPreviewImages",VIDEO="allowPreviewVideo";
    private static final String DATA="Loại tệp này đang bị chặn trên mạng tính phí. Hãy dùng mạng không tính phí hoặc thay đổi trong Cài đặt.";
    private static final String SWITCHED="Đường truyền đã thay đổi. Đã dừng tải để tránh tốn dữ liệu.";
    private static final String FAILED="Không nhận được tệp hợp lệ. Hãy tải lại hội thoại rồi thử lại.";
    private Link.Session peer;
    private String rid="",mime="",kind="",resource="";
    private boolean limited,legacy;
    private int size;
    private long deadline,lastProgress;
    private MediaData.Window window;
    private RandomAccessFile file;
    private Network network;
    private ConnectivityManager.NetworkCallback watch;
    private ScheduledFuture<?> timeout;

    MediaTransfer(Context context,Consumer<String> output,Predicate<Link.Session> active,ExecutorService sender,ScheduledExecutorService executor){
        app=context;emit=output;interactive=active;writer=sender;pool=executor;
        prefs=app.getSharedPreferences("umi-media",Context.MODE_PRIVATE);
        manager=app.getSystemService(ConnectivityManager.class);
    }
    private boolean images(){return prefs.getBoolean(IMAGE,false);}
    private boolean videos(){return prefs.getBoolean(VIDEO,false);}
    void settings(){emit.accept(Link.obj("kind","mediaPolicy","images",images(),"videos",videos()).toString());}
    synchronized void setting(JSONObject msg){
        String key=msg.optString("target");
        if(!("images".equals(key)||"videos".equals(key))||!(msg.opt("value") instanceof Boolean))return;
        prefs.edit().putBoolean("images".equals(key)?IMAGE:VIDEO,msg.optBoolean("value")).apply();
        if(peer!=null&&resource.isEmpty()&&!permitted(limited,"video".equals(kind)))error(DATA,"blocked");
        settings();
    }
    private boolean permitted(boolean restricted,boolean video){
        return MediaData.permitted(restricted,video,images(),videos());
    }
    private boolean usb(Link.Session s){return s!=null&&"usb".equals(s.via)&&s.tls.getInetAddress()!=null&&s.tls.getInetAddress().isLoopbackAddress();}
    private Network current(){
        try{return manager==null?null:manager.getActiveNetwork();}catch(RuntimeException e){return null;}
    }
    private boolean restricted(Network n){
        try{
            NetworkCapabilities c=n==null||manager==null?null:manager.getNetworkCapabilities(n);
            if(c==null)return true;
            return MediaData.limited(false,true,c.hasTransport(NetworkCapabilities.TRANSPORT_WIFI)||c.hasTransport(NetworkCapabilities.TRANSPORT_ETHERNET),
                c.hasTransport(NetworkCapabilities.TRANSPORT_CELLULAR),c.hasTransport(NetworkCapabilities.TRANSPORT_VPN),
                c.hasCapability(NetworkCapabilities.NET_CAPABILITY_NOT_METERED)&&!manager.isActiveNetworkMetered());
        }catch(RuntimeException e){return true;}
    }
    boolean imageUpload(Link.Session s,String request){
        if(s!=null&&interactive.test(s)&&permitted(!usb(s)&&restricted(current()),false))return true;
        emit.accept(Link.obj("kind","error","rid",request,"message","Ảnh chưa gửi. Kiểm tra kết nối và quyền ảnh trong Cài đặt → Ảnh và video.").toString());
        return false;
    }
    private boolean guard(){
        if(peer==null||!interactive.test(peer))return false;
        if(usb(peer))return true;
        Network now=current();
        boolean blocked=restricted(now);
        return Objects.equals(network,now)&&limited==blocked&&permitted(blocked,"video".equals(kind));
    }
    private void observe(){
        if(usb(peer))return;
        final String token=rid;
        watch=new ConnectivityManager.NetworkCallback(){
            private void changed(Network n,boolean lost){
                synchronized(MediaTransfer.this){
                    if(watch!=this||!rid.equals(token)||!resource.isEmpty())return;
                    // A transfer never migrates to a different default network.
                    if(lost?Objects.equals(network,n):!Objects.equals(network,n)||!guard())error(SWITCHED,"changed");
                }
            }
            @Override public void onAvailable(Network n){changed(n,false);}
            @Override public void onLost(Network n){changed(n,true);}
            @Override public void onCapabilitiesChanged(Network n,NetworkCapabilities caps){
                synchronized(MediaTransfer.this){
                    if(watch==this&&Objects.equals(network,n)&&!limited&&
                        (caps.hasTransport(NetworkCapabilities.TRANSPORT_CELLULAR)||caps.hasTransport(NetworkCapabilities.TRANSPORT_VPN)||
                        !caps.hasCapability(NetworkCapabilities.NET_CAPABILITY_NOT_METERED)))error(SWITCHED,"changed");
                }
                changed(n,false);
            }
        };
        manager.registerDefaultNetworkCallback(watch);
    }
    private void unwatch(){
        if(watch!=null){try{manager.unregisterNetworkCallback(watch);}catch(RuntimeException ignored){}watch=null;}
        if(timeout!=null){timeout.cancel(false);timeout=null;}
    }
    private void checkTimeout(){
        synchronized(this){
            if(peer==null||!resource.isEmpty())return;
            long left=deadline-Link.now();
            if(left<=0)error("PC chưa gửi tiếp dữ liệu. Đã dừng tải.","timeout");
            else timeout=pool.schedule(this::checkTimeout,left,TimeUnit.MILLISECONDS);
        }
    }
    synchronized void start(Link.Session s,JSONObject input,boolean old){
        clear(false);
        String id=input.optString("rid");
        if(!id.matches("[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}"))return;
        rid=id;kind=old?"image":input.optString("mediaKind");legacy=old;
        long expected=input.optLong("size",-1);
        mime=input.optString("mime");
        if(!old&&!MediaData.valid(kind,mime,expected)){error("Tệp quá lớn hoặc định dạng chưa được hỗ trợ.","invalid");return;}
        if(s==null||!interactive.test(s)){error("Cần kết nối lại với PC.","offline");return;}
        size=old?0:(int)expected;
        network=usb(s)?null:current();limited=!usb(s)&&restricted(network);
        if(!permitted(limited,"video".equals(kind))){error(DATA,"blocked");return;}
        if(limited&&"video".equals(kind)&&!input.optBoolean("confirmed")){
            error("Mạng hiện tại có thể tính phí. Xác nhận dung lượng trước khi tải video.","confirm");return;
        }
        peer=s;
        try{
            observe();
            deadline=Link.now()+35000;
            timeout=pool.schedule(this::checkTimeout,35000,TimeUnit.MILLISECONDS);
            JSONObject request=Link.obj("op",old?"photo":"mediaStart","rid",rid,"project",input.optString("project"),
                "thread",input.optString("thread"),"item",input.optString("item"),"cursor",input.optString("cursor"),
                "key",input.optString("key"),"mediaKind",kind,"size",size,"index",input.optInt("index",0));
            transmit(request);
        }catch(RuntimeException e){error("Chưa kiểm tra được đường truyền. Hãy thử lại.","offline");}
    }
    private void transmit(JSONObject msg){
        final Link.Session session=peer;
        final String token=rid;
        writer.execute(()->{
            synchronized(MediaTransfer.this){
                if(peer!=session||!rid.equals(token)||!resource.isEmpty())return;
                if(!guard()){error(SWITCHED,"changed");return;}
            }
            try{session.send(msg);}catch(IOException e){session.close();}
        });
    }
    private void pull(){
        int offset=window.requested;
        int count=window.grant(limited);
        if(count>0)transmit(Link.obj("op","mediaPull","rid",rid,"offset",offset,"chunks",count));
    }
    synchronized void packet(Link.Session s,JSONObject msg){
        if(s!=peer||!rid.equals(msg.optString("rid"))||!resource.isEmpty())return;
        String event=msg.optString("kind");
        if("mediaError".equals(event)||"error".equals(event)){error(msg.optString("message",FAILED),"pc");return;}
        if(!guard()){error(SWITCHED,"changed");return;}
        if(file!=null)return;
        try{
            if(legacy&&"threadPhoto".equals(event)){
                String data=msg.optString("url");int prefix=data.indexOf(";base64,");
                if(!data.startsWith("data:image/")||prefix<6||prefix>30||data.length()>1650000)throw new IOException();
                mime=data.substring(5,prefix);
                byte[] decoded=Base64.decode(data.substring(prefix+8),Base64.NO_WRAP);
                size=decoded.length;
                if(!MediaData.valid(kind,mime,size))throw new IOException();
                file=MediaData.anonymous(app.getCacheDir(),size);
                file.write(decoded);ready();return;
            }
            if(legacy||!"mediaInfo".equals(event)||size!=msg.optLong("size")||!mime.equals(msg.optString("mime"))||
                !kind.equals(msg.optString("mediaKind"))||!MediaData.valid(kind,mime,size))throw new IOException();
            file=MediaData.anonymous(app.getCacheDir(),size);
            window=new MediaData.Window(rid,size);
            deadline=Link.now()+35000;
            pull();if(!limited)pull();
        }catch(IOException|RuntimeException e){
            error("space".equals(e.getMessage())?"Điện thoại không còn đủ chỗ trống để xem tệp này.":FAILED,"file");
        }
    }
    synchronized boolean owns(String request){return peer!=null&&rid.equals(request);}
    synchronized void bytes(Link.Session s,byte[] frame){
        if(peer!=s||window==null||file==null||!resource.isEmpty())return;
        try{
            if(!window.consume(frame))return;
            if(!guard()){error(SWITCHED,"changed");return;}
            file.write(frame,MediaData.HEADER,frame.length-MediaData.HEADER);
            long now=Link.now();deadline=now+35000;
            if(window.received==size){ready();return;}
            if(now-lastProgress>=150){
                emit.accept(Link.obj("kind","mediaProgress","rid",rid,"received",window.received,"size",size).toString());
                lastProgress=now;
            }
            pull();
        }catch(IOException|RuntimeException e){error(FAILED,"file");}
    }
    private void ready()throws IOException{
        if(file.length()!=size||!guard())throw new IOException();
        if("image".equals(kind)){
            BitmapFactory.Options bounds=new BitmapFactory.Options();bounds.inJustDecodeBounds=true;
            try(InputStream in=MediaData.Range.parse(null,size).readFrom(file.getChannel())){
                BitmapFactory.decodeStream(in,null,bounds);
            }
            if(bounds.outWidth<=0||bounds.outHeight<=0||bounds.outWidth>24000||bounds.outHeight>24000||
                (long)bounds.outWidth*bounds.outHeight>64000000L)throw new IOException();
        }
        unwatch();window=null;
        resource="media/"+UUID.randomUUID().toString();
        emit.accept(Link.obj("kind","mediaReady","rid",rid,"url",resource).toString());
    }
    synchronized WebResourceResponse resource(String path,String method,Map<String,String> headers){
        if(file==null||resource.isEmpty()||!resource.equals(path)||!"GET".equals(method)||peer==null||!interactive.test(peer))return null;
        String header=null;
        for(Map.Entry<String,String> h:headers.entrySet())if("Range".equalsIgnoreCase(h.getKey()))header=h.getValue();
        MediaData.Range range=MediaData.Range.parse(header,size);
        Map<String,String> result=new HashMap<>();
        result.put("Accept-Ranges","bytes");result.put("Cache-Control","no-store, max-age=0");
        result.put("X-Content-Type-Options","nosniff");result.put("Cross-Origin-Resource-Policy","same-origin");
        if(range==null){
            result.put("Content-Range","bytes */"+size);result.put("Content-Length","0");
            return new WebResourceResponse(mime,null,416,"Range Not Satisfiable",result,new ByteArrayInputStream(new byte[0]));
        }
        result.put("Content-Length",String.valueOf(range.length()));
        if(range.partial)result.put("Content-Range","bytes "+range.start+"-"+range.end+"/"+size);
        return new WebResourceResponse(mime,null,range.partial?206:200,range.partial?"Partial Content":"OK",
            result,range.readFrom(file.getChannel()));
    }
    private void error(String message,String code){
        String token=rid;clear(false);
        emit.accept(Link.obj("kind","mediaError","rid",token,"message",message,"code",code).toString());
    }
    synchronized void close(String request){if(request.equals(rid))clear(false);}
    synchronized void clear(boolean notify){
        final Link.Session session=peer;
        final String token=rid;
        boolean stop=session!=null&&!legacy&&resource.isEmpty();
        unwatch();
        peer=null;window=null;network=null;rid="";resource="";mime="";kind="";size=0;lastProgress=0;legacy=false;
        if(file!=null){try{file.close();}catch(IOException ignored){}file=null;}
        if(stop&&!writer.isShutdown())try{
            writer.execute(()->{try{session.send(Link.obj("op","mediaStop","rid",token));}catch(IOException ignored){}});
        }catch(RejectedExecutionException ignored){}
        if(notify)emit.accept(Link.obj("kind","mediaCleared").toString());
    }
}
