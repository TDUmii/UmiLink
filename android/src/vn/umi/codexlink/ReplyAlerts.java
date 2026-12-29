package vn.umi.codexlink;

import android.Manifest;
import android.app.*;
import android.content.*;
import android.content.pm.PackageManager;
import android.net.Uri;
import android.os.*;
import android.provider.Settings;
import org.json.*;
import java.util.*;

final class ReplyAlerts {
    private static final String CHANNEL="umi.codex.replies.v1";
    private static final String OPEN="vn.umi.codexlink.ANSWER";
    private static final int REQUEST=173,ID=7170;
    private final MainActivity activity;
    private final NotificationManager manager;
    private final SharedPreferences prefs;
    private final Handler handler=new Handler(Looper.getMainLooper());
    private final Set<String> posted=new HashSet<>();
    private final Set<String> seen=new LinkedHashSet<>();
    private final Runnable timeout=()->endWaiting();
    private boolean connected,running,visible,destroyed,permissionPending;
    private String host="",requested="",requestedHost="";
    private JSONArray pending=new JSONArray();
    private boolean hydrated;
    ReplyAlerts(MainActivity activity){
        this.activity=activity;
        manager=activity.getSystemService(NotificationManager.class);
        prefs=activity.getSharedPreferences("link-v1",Context.MODE_PRIVATE);
        NotificationChannel replies=new NotificationChannel(CHANNEL,"Codex cần phản hồi",NotificationManager.IMPORTANCE_HIGH);
        replies.setDescription("Chỉ khi có câu hỏi hoặc yêu cầu xác nhận chưa xử lý.");
        replies.setLockscreenVisibility(Notification.VISIBILITY_PRIVATE);
        manager.createNotificationChannel(replies);
        ConnectedService.register(this);
        // A fresh activity must not leave notifications from a terminated session.
        try{for(android.service.notification.StatusBarNotification n:manager.getActiveNotifications())
            if(n.getId()==ID&&n.getTag()!=null&&n.getTag().startsWith("reply:"))manager.cancel(n.getTag(),ID);
        }catch(Exception ignored){}
    }
    private boolean enabled(){return prefs.getBoolean("reply-alerts",granted());}
    private boolean backgroundEnabled(){return prefs.getBoolean("keep-connection",enabled());}
    void background(boolean value){
        prefs.edit().putBoolean("keep-connection",value).apply();
        if(value&&!granted()){state();openPermission();return;}
        manage();
    }
    private boolean granted(){
        NotificationChannel ch=manager.getNotificationChannel(CHANNEL);
        return manager.areNotificationsEnabled()&&(ch==null||ch.getImportance()!=NotificationManager.IMPORTANCE_NONE)&&
            (Build.VERSION.SDK_INT<33||activity.checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS)==PackageManager.PERMISSION_GRANTED);
    }
    boolean holding(){return running;}
    private void state(){
        if(!destroyed)activity.emit(Link.obj("kind","alertSettings","enabled",enabled(),"granted",granted(),"running",running,"background",backgroundEnabled()).toString());
    }
    void visible(boolean on){
        visible=on;
        if(on){manage();deliverTap();}
    }
    void ready(){state();deliverTap();}
    void settings(boolean value){
        prefs.edit().putBoolean("reply-alerts",value).putBoolean("keep-connection",value||backgroundEnabled()).apply();
        if(value&&!granted()){openPermission();return;}
        manage();
    }
    void openPermission(){
        if(!visible||destroyed)return;
        if(Build.VERSION.SDK_INT>=33&&activity.checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS)!=PackageManager.PERMISSION_GRANTED
            &&(!prefs.getBoolean("alerts-asked",false)||activity.shouldShowRequestPermissionRationale(Manifest.permission.POST_NOTIFICATIONS))){
            ask();return;
        }
        try{
            Intent i=new Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS).putExtra(Settings.EXTRA_APP_PACKAGE,activity.getPackageName());
            activity.startActivity(i);
        }catch(Exception ignored){}
    }
    private void ask(){
        if(permissionPending||!visible||destroyed||Build.VERSION.SDK_INT<33)return;
        permissionPending=true;prefs.edit().putBoolean("alerts-asked",true).apply();
        activity.requestPermissions(new String[]{Manifest.permission.POST_NOTIFICATIONS},REQUEST);
    }
    void permission(int code){if(code==REQUEST){permissionPending=false;manage();}}
    void packet(JSONObject p){
        String kind=p.optString("kind");
        if(!"mobile".equals(kind)&&!"state".equals(kind))return;
        handler.post(()->{
            if(destroyed)return;
            if("mobile".equals(kind)){
                String next=p.optString("selected");
                boolean online="online".equals(p.optString("status"));
                boolean change=!next.equals(host);
                if(change){clear();seen.clear();host=next;}
                if(change||!online){pending=new JSONArray();hydrated=false;}
                if(online!=connected||change){
                    connected=online;
                    if(online)handler.removeCallbacks(timeout);
                    else{
                        clear();
                        if(host.isEmpty()||"error".equals(p.optString("status")))stop();
                        else if(running){handler.removeCallbacks(timeout);handler.postDelayed(timeout,backgroundEnabled()?15*60*1000L:60000L);}
                    }
                    manage();
                }
            }else if(connected){
                pending=p.optJSONArray("pending");if(pending==null)pending=new JSONArray();
                hydrated=true;
                sync();deliverTap();
            }
        });
    }
    private void manage(){
        if(destroyed)return;
        // Basic chat never triggers a permission dialog. Only an explicit tap
        // on a notification or background control requests Android permission.
        if(!enabled()||!granted())clear();
        if(!backgroundEnabled()||!granted())stop();
        if(connected){
            if(visible&&!running&&backgroundEnabled()&&granted()){
                running=true;
                try{activity.startForegroundService(new Intent(activity,ConnectedService.class));}
                catch(RuntimeException e){running=false;}
            }
            sync();
        }
        state();
    }
    private void sync(){
        if(!connected||!enabled()||!granted()||!hydrated)return;
        Set<String> next=new HashSet<>();
        for(int i=0;i<pending.length();i++){
            JSONObject card=pending.optJSONObject(i);if(card==null)continue;
            String key=card.optString("ticket");
            if(!key.matches("[a-zA-Z0-9_-]{8,60}"))continue;
            next.add(key);
            if(!posted.contains(key)){
                boolean first=seen.add(key);
                try{post(card,key,first);posted.add(key);}catch(RuntimeException ignored){}
            }
        }
        for(String key:new HashSet<>(posted))if(!next.contains(key)){manager.cancel("reply:"+key,ID);posted.remove(key);}
        while(seen.size()>384)seen.remove(seen.iterator().next());
    }
    private void post(JSONObject card,String key,boolean first){
        String title="question".equals(card.optString("type"))?"Codex cần bạn trả lời":"Codex cần bạn xác nhận";
        // No prompt, command, project path or answer is written to Android notification history.
        String note="Chạm để mở yêu cầu trong Umi Link.";
        Intent intent=new Intent(activity,MainActivity.class).setAction(OPEN)
            .setData(new Uri.Builder().scheme("umilink").authority("reply").appendPath(host).appendPath(key).build())
            .addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP|Intent.FLAG_ACTIVITY_SINGLE_TOP);
        PendingIntent tap=PendingIntent.getActivity(activity,0,intent,PendingIntent.FLAG_UPDATE_CURRENT|PendingIntent.FLAG_IMMUTABLE);
        int icon=activity.getResources().getIdentifier("ic_reply_notice","drawable",activity.getPackageName());
        Notification pub=new Notification.Builder(activity,CHANNEL).setSmallIcon(icon).setContentTitle("Umi Link")
            .setContentText("Có yêu cầu cần bạn phản hồi.").build();
        Notification.Builder message=new Notification.Builder(activity,CHANNEL)
            .setSmallIcon(icon).setCategory(Notification.CATEGORY_MESSAGE).setContentTitle(title).setContentText(note)
            .setStyle(new Notification.BigTextStyle().bigText(note)).setContentIntent(tap)
            .setPublicVersion(pub).setVisibility(Notification.VISIBILITY_PRIVATE)
            .setAutoCancel(true).setOnlyAlertOnce(true).setShowWhen(true)
            .addAction(new Notification.Action.Builder(null,"Mở để trả lời",tap).build());
        if(!first&&Build.VERSION.SDK_INT>=26)message.setGroup("umi.reconnected").setGroupAlertBehavior(Notification.GROUP_ALERT_SUMMARY);
        manager.notify("reply:"+key,ID,message.build());
    }
    void tap(Intent intent){
        if(intent==null||!OPEN.equals(intent.getAction()))return;
        Uri uri=intent.getData();
        if(uri==null||!"umilink".equals(uri.getScheme())||!"reply".equals(uri.getAuthority()))return;
        List<String> parts=uri.getPathSegments();if(parts.size()!=2)return;
        if(!parts.get(0).matches("[A-F0-9]{24}")||!parts.get(1).matches("[a-zA-Z0-9_-]{8,60}"))return;
        requestedHost=parts.get(0);requested=parts.get(1);deliverTap();
    }
    private void deliverTap(){
        if(!visible||destroyed||requested.isEmpty()||!connected||!hydrated||!activity.bridgeReady())return;
        boolean found=false;
        if(requestedHost.equals(host))for(int i=0;i<pending.length();i++){
            JSONObject p=pending.optJSONObject(i);if(p!=null&&requested.equals(p.optString("ticket"))){found=true;break;}
        }
        if(found)activity.emit(Link.obj("kind","focusReply","ticket",requested,"host",host).toString());
        else activity.emit(Link.obj("kind","toast","message","Yêu cầu đã được xử lý hoặc không còn trên máy này.").toString());
        requested="";requestedHost="";
    }
    private void clear(){
        for(String key:posted)manager.cancel("reply:"+key,ID);
        posted.clear();
    }
    private void stop(){
        handler.removeCallbacks(timeout);
        if(!running)return;
        running=false;activity.stopService(new Intent(activity,ConnectedService.class));
    }
    private void endWaiting(){if(!connected){stop();state();activity.pauseIfHidden();}}
    void disconnect(){clear();stop();activity.disconnectLink();}
    void destroy(){
        destroyed=true;handler.removeCallbacksAndMessages(null);clear();stop();ConnectedService.unregister(this);
    }
}
