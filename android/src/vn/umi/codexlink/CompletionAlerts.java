package vn.umi.codexlink;

import android.app.*;
import android.content.*;
import android.net.Uri;
import org.json.*;
import java.util.*;

// Only the main thread calls this class. A notification never contains a
// project name, prompt, response, path or conversation title.
final class CompletionAlerts {
    private static final String CHANNEL="umi.codex.finished.v1",OPEN="vn.umi.codexlink.FINISHED";
    private static final int ID=7173;
    private final MainActivity owner;
    private final SharedPreferences prefs;
    private final NotificationManager manager;
    private final CompletionCursor cursor=new CompletionCursor();
    private final Set<String> projects=new HashSet<>();
    private String requestedHost="",requestedThread="",requestedProject="";
    private boolean ready;
    CompletionAlerts(MainActivity app,SharedPreferences store,NotificationManager notifications){
        owner=app;prefs=store;manager=notifications;
        NotificationChannel channel=new NotificationChannel(CHANNEL,"Codex đã làm xong",NotificationManager.IMPORTANCE_HIGH);
        channel.setDescription("Báo khi một lượt Codex hoàn tất. Chạm để mở hội thoại.");
        channel.setLockscreenVisibility(Notification.VISIBILITY_PRIVATE);
        manager.createNotificationChannel(channel);
    }
    boolean enabled(){return prefs.getBoolean("finish-alerts",true);}
    boolean allowed(){
        NotificationChannel channel=manager.getNotificationChannel(CHANNEL);
        return manager.areNotificationsEnabled()&&channel!=null&&channel.getImportance()!=NotificationManager.IMPORTANCE_NONE;
    }
    void leave(String host){
        cursor.reset();projects.clear();ready=false;
        if(!host.isEmpty())cancel(host);
    }
    void cancel(String host){
        try{for(android.service.notification.StatusBarNotification n:manager.getActiveNotifications())
            if(n.getId()==ID&&n.getTag()!=null&&n.getTag().startsWith("finish:"+host))manager.cancel(n.getTag(),ID);
        }catch(RuntimeException ignored){}
    }
    private static boolean valid(String computer,String project,String thread){
        return computer.matches("[A-F0-9]{24}")&&project.matches("[A-Za-z0-9_-]{1,40}")&&
            thread.matches("(?i)[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}");
    }
    void packet(String host,JSONObject state,boolean visible,boolean running){
        projects.clear();
        JSONArray folders=state.optJSONArray("projects");
        if(folders!=null)for(int i=0;i<folders.length();i++){
            JSONObject folder=folders.optJSONObject(i);if(folder!=null)projects.add(folder.optString("id"));
        }
        ready="ready".equals(state.optString("status"))&&(!state.optBoolean("library")||state.optBoolean("libraryReady",true));
        JSONObject feed=state.optJSONObject("completions");
        if(feed==null)return;
        String epoch=feed.optString("epoch");
        JSONArray rows=feed.optJSONArray("items");
        if(!epoch.matches("[a-f0-9]{24}")||rows==null||rows.length()>24)return;
        long through=feed.optLong("through",-1),prior=cursor.advance(host,epoch,through);
        if(!enabled()||prior>=through)return;
        // On reconnect the latest completed turn of each chat is sufficient.
        Set<String> posted=new HashSet<>();
        for(int i=rows.length()-1;i>=0;i--){
            JSONObject row=rows.optJSONObject(i);if(row==null)continue;
            long sequence=row.optLong("sequence",-1);
            String thread=row.optString("thread"),project=row.optString("project");
            if(sequence<=prior||sequence>through||!valid(host,project,thread)||!projects.contains(project)||!posted.add(thread))continue;
            if(visible&&owner.isInteractive()){
                owner.emit(Link.obj("kind","turnAlert","host",host,"thread",thread,"project",project).toString());
            }else if(running&&allowed()){
                try{post(host,project,thread);}catch(RuntimeException ignored){}
            }
        }
    }
    private void post(String host,String project,String thread){
        // The exported activity accepts navigation only from our immutable
        // pending intent. Never accept a target supplied by a network peer.
        String nonce=prefs.getString("finish-tap","");
        if(nonce.isEmpty()){nonce=UUID.randomUUID().toString();prefs.edit().putString("finish-tap",nonce).apply();}
        String route=UUID.nameUUIDFromBytes((host+thread).getBytes(java.nio.charset.StandardCharsets.US_ASCII)).toString();
        Intent intent=new Intent(owner,MainActivity.class).setAction(OPEN)
            .setData(new Uri.Builder().scheme("umilink").authority("finished").appendPath(route).build())
            .putExtra("check",nonce).putExtra("host",host).putExtra("thread",thread).putExtra("project",project)
            .addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP|Intent.FLAG_ACTIVITY_SINGLE_TOP);
        PendingIntent tap=PendingIntent.getActivity(owner,ID,intent,PendingIntent.FLAG_UPDATE_CURRENT|PendingIntent.FLAG_IMMUTABLE);
        int icon=owner.getResources().getIdentifier("ic_reply_notice","drawable",owner.getPackageName());
        Notification pub=new Notification.Builder(owner,CHANNEL).setSmallIcon(icon).setContentTitle("Umi Link")
            .setContentText("Có kết quả mới.").build();
        manager.notify("finish:"+host+":"+route,ID,new Notification.Builder(owner,CHANNEL)
            .setSmallIcon(icon).setContentTitle("Codex đã làm xong").setContentText("Chạm để xem kết quả trong hội thoại.")
            .setContentIntent(tap).setVisibility(Notification.VISIBILITY_PRIVATE).setPublicVersion(pub).setAutoCancel(true)
            .setCategory(Notification.CATEGORY_MESSAGE).setTimeoutAfter(12*60*60*1000L).build());
    }
    boolean tap(Intent intent){
        if(intent==null||!OPEN.equals(intent.getAction()))return false;
        String check=prefs.getString("finish-tap","");
        String host=intent.getStringExtra("host"),project=intent.getStringExtra("project"),thread=intent.getStringExtra("thread");
        if(!check.isEmpty()&&check.equals(intent.getStringExtra("check"))&&enabled()&&host!=null&&project!=null&&thread!=null&&valid(host,project,thread)){
            requestedHost=host;requestedProject=project;requestedThread=thread;
            intent.removeExtra("check");
        }
        return true;
    }
    void deliver(String host){
        if(requestedThread.isEmpty()||!owner.isInteractive()||!owner.bridgeReady())return;
        if(requestedHost.equals(host)&&!projects.contains(requestedProject)&&!ready)return;
        if(requestedHost.equals(host)&&projects.contains(requestedProject)&&enabled())
            owner.emit(Link.obj("kind","focusFinished","host",host,"project",requestedProject,"thread",requestedThread).toString());
        else owner.emit(Link.obj("kind","toast","message","Hội thoại không còn trong các dự án của PC này.").toString());
        requestedHost="";requestedProject="";requestedThread="";
    }
}
