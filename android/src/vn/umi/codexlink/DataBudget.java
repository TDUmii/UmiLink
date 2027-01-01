package vn.umi.codexlink;

import android.content.Context;
import android.content.SharedPreferences;
import android.net.ConnectivityManager;
import android.net.Network;
import android.net.NetworkCapabilities;
import android.os.SystemClock;
import org.json.JSONObject;
import java.io.IOException;
import java.time.ZoneId;
import java.util.function.Consumer;

// One allowance per Android installation, shared across every paired PC.
// Counts application traffic in both directions, not the SIM bill. Do not use
// device-wide traffic totals: the relay also uses a private loopback socket.
final class DataBudget {
    static final String STOP="Đã tạm dừng dữ liệu tính phí. Dùng USB, Wi-Fi không tính phí hoặc điều chỉnh ngân sách.";
    static final String FILE="Tệp vượt phần ngân sách còn lại. Dùng Wi-Fi không tính phí hoặc tăng ngân sách.";
    static final class Limit extends IOException {Limit(){super(STOP);}}
    private final SharedPreferences prefs;
    private final MonthlyUsage usage;
    private final ConnectivityManager manager;
    private final Consumer<String> emit;
    private final ConnectivityManager.NetworkCallback watch;
    private boolean restricted=true,closed,dirty;
    private Network active;
    private long revision,routeRevision;
    private boolean validated,networkKnown;
    private long saved,lastSave,lastView,lastCheck,nextMonth;
    private String previous="";
    DataBudget(Context app,Consumer<String> output){
        emit=output;
        prefs=app.getSharedPreferences("umi-usage",Context.MODE_PRIVATE);
        manager=app.getSystemService(ConnectivityManager.class);
        usage=new MonthlyUsage(prefs.getString("period",""),prefs.getLong("used",0L),prefs.getInt("cap",0),System.currentTimeMillis(),ZoneId.systemDefault());
        nextMonth=usage.resetAt(ZoneId.systemDefault());
        saved=usage.used();
        if(!usage.period().equals(prefs.getString("period","")))save();
        watch=new ConnectivityManager.NetworkCallback(){
            @Override public void onAvailable(Network n){networkChanged();}
            @Override public void onLost(Network n){networkChanged();}
            @Override public void onCapabilitiesChanged(Network n,NetworkCapabilities caps){networkChanged();}
        };
        try{if(manager!=null)manager.registerDefaultNetworkCallback(watch);}catch(RuntimeException ignored){}
        refresh();
    }
    static boolean metered(ConnectivityManager cm,Network n){
        try{
            NetworkCapabilities c=cm==null||n==null?null:cm.getNetworkCapabilities(n);
            return c==null||MediaData.limited(false,true,c.hasTransport(NetworkCapabilities.TRANSPORT_WIFI)||
                c.hasTransport(NetworkCapabilities.TRANSPORT_ETHERNET),c.hasTransport(NetworkCapabilities.TRANSPORT_CELLULAR),
                c.hasTransport(NetworkCapabilities.TRANSPORT_VPN),
                c.hasCapability(NetworkCapabilities.NET_CAPABILITY_NOT_METERED)&&!cm.isActiveNetworkMetered());
        }catch(RuntimeException ignored){return true;}
    }
    private synchronized void refresh(){
        if(closed)return;
        Network next=null;
        boolean ready=false;
        try{
            if(manager!=null){
                next=manager.getActiveNetwork();
                NetworkCapabilities caps=next==null?null:manager.getNetworkCapabilities(next);
                ready=caps!=null&&caps.hasCapability(NetworkCapabilities.NET_CAPABILITY_VALIDATED);
                networkKnown=true;
            }
        }catch(RuntimeException ignored){networkKnown=false;}
        boolean paid=metered(manager,next);
        boolean changed=!java.util.Objects.equals(active,next);
        if(paid!=restricted||changed)revision++;
        if(changed||ready&&!validated)routeRevision++;
        active=next;restricted=paid;validated=ready;
    }
    private synchronized void networkChanged(){
        if(closed)return;
        boolean old=restricted;refresh();
        if(old!=restricted)publish(true);
    }
    private void roll(){
        long time=System.currentTimeMillis();
        if(time<nextMonth)return;
        ZoneId zone=ZoneId.systemDefault();
        if(usage.advance(time,zone))save();
        nextMonth=usage.resetAt(zone);
    }
    private void save(){
        if(closed)return;
        prefs.edit().putString("period",usage.period()).putLong("used",usage.used()).putInt("cap",usage.limitMb()).apply();
        saved=usage.used();dirty=false;lastSave=SystemClock.elapsedRealtime();
    }
    private void publish(boolean force){
        if(closed)return;
        String view=Link.obj("kind","dataUsage","used",usage.used(),"limitMb",usage.limitMb(),"period",usage.period(),
            "resetAt",nextMonth,"networkRevision",revision,"metered",restricted,"paused",restricted&&usage.paused(),"warning",usage.warning()).toString();
        lastView=SystemClock.elapsedRealtime();
        if(force||!view.equals(previous)){previous=view;emit.accept(view);}
    }
    synchronized void status(){refresh();roll();publish(true);}
    synchronized void configure(JSONObject cmd){
        Object n=cmd.opt("limitMb");
        if(!(n instanceof Integer||n instanceof Long))return;
        roll();
        if(!usage.configure(((Number)n).longValue()))return;
        save();refresh();publish(true);
    }
    synchronized void tick(){
        if(closed)return;
        long now=SystemClock.elapsedRealtime();
        if(now-lastCheck>4000){
            lastCheck=now;
            ZoneId zone=ZoneId.systemDefault();
            nextMonth=usage.resetAt(zone);roll();
            refresh();publish(false);
        }
        if(dirty&&now-lastSave>10000)save();
    }
    synchronized void flush(){if(dirty)save();}
    synchronized boolean monitorAllowed(long consent){
        refresh();roll();
        return !closed&&(!restricted||consent==revision&&!usage.paused()&&usage.fits(2048));
    }
    synchronized boolean metered(){return restricted;}
    synchronized long routeRevision(){return routeRevision;}
    synchronized boolean offline(){return networkKnown&&active==null;}
    synchronized long networkRevision(){return revision;}
    synchronized boolean paused(){roll();return restricted&&usage.paused();}
    synchronized boolean fits(long size){roll();return !restricted||usage.fits(size);}
    synchronized boolean mediaFits(long size){roll();return usage.mediaFits(size);}
    synchronized void connection(boolean autoCheck)throws Limit{
        refresh();roll();
        if(!restricted)return;
        if(autoCheck||!usage.fits(12_288))throw new Limit();
        transfer(12_288,false);
    }
    synchronized void received(int cost,boolean more)throws Limit{
        transfer(cost,true);
        if(more&&paused())throw new Limit();
    }
    synchronized void sending(int length)throws Limit{
        // Include application framing and an estimate for TLS/TCP on this
        // channel. A WebSocket relay must not count the local pipe a second time.
        transfer(MonthlyUsage.frameCost(length),false);
    }
    synchronized void transfer(int bytes,boolean received)throws Limit{
        if(closed)throw new Limit();
        if(!restricted)return;
        roll();
        boolean before=usage.warning(),stopped=usage.paused();
        boolean allowed=usage.charge(bytes,received);
        dirty=saved!=usage.used();
        boolean urgent=before!=usage.warning()||stopped!=usage.paused();
        if(urgent||usage.used()-saved>=262144)save();
        if(urgent||SystemClock.elapsedRealtime()-lastView>=1300)publish(false);
        if(!allowed)throw new Limit();
    }
    synchronized void close(){
        flush();closed=true;
        try{if(manager!=null)manager.unregisterNetworkCallback(watch);}catch(RuntimeException ignored){}
    }
}
