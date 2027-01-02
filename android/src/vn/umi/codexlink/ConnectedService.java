package vn.umi.codexlink;

import android.app.*;
import android.content.*;
import android.content.pm.ServiceInfo;
import android.os.*;
import java.lang.ref.WeakReference;

// This foreground service exists only for an already paired, user-visible session.
// It cannot start a connection, and Android never restarts it after the user stops it.
public final class ConnectedService extends Service {
    static final String CHANNEL="umi.link.session.v1";
    static final String END="vn.umi.codexlink.DISCONNECT";
    private static final int ID=7167;
    private static WeakReference<ReplyAlerts> owner=new WeakReference<>(null);
    static void register(ReplyAlerts instance){owner=new WeakReference<>(instance);}
    static void unregister(ReplyAlerts instance){if(owner.get()==instance)owner.clear();}
    private static void channel(Context c){
        NotificationChannel info=new NotificationChannel(CHANNEL,"Kết nối đang hoạt động",NotificationManager.IMPORTANCE_LOW);
        info.setShowBadge(false);info.setSound(null,null);info.enableVibration(false);
        info.setDescription("Dòng trạng thái im lặng khi chờ câu hỏi và kết quả từ PC.");
        c.getSystemService(NotificationManager.class).createNotificationChannel(info);
    }
    @Override public void onCreate(){super.onCreate();channel(this);}
    @Override public int onStartCommand(Intent intent,int flags,int startId){
        ReplyAlerts a=owner.get();
        if(intent!=null&&END.equals(intent.getAction())){
            if(a!=null)a.disconnect();stopForeground(STOP_FOREGROUND_REMOVE);stopSelf();
            return START_NOT_STICKY;
        }
        PendingIntent app=PendingIntent.getActivity(this,10,new Intent(this,MainActivity.class).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP),PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT);
        PendingIntent end=PendingIntent.getService(this,11,new Intent(this,ConnectedService.class).setAction(END),PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT);
        int icon=getResources().getIdentifier("ic_link_notice","drawable",getPackageName());
        Notification note=new Notification.Builder(this,CHANNEL).setSmallIcon(icon)
            .setContentTitle("Umi Link đang kết nối").setContentText("Giữ kết nối với máy tính.")
            .setContentIntent(app).setGroup("umi.connection").setGroupAlertBehavior(Notification.GROUP_ALERT_SUMMARY)
            .setShowWhen(false).setOnlyAlertOnce(true).setOngoing(true)
            .setVisibility(Notification.VISIBILITY_PRIVATE).setCategory(Notification.CATEGORY_SERVICE)
            .addAction(new Notification.Action.Builder(null,"Ngắt kết nối",end).build()).build();
        if(Build.VERSION.SDK_INT>=29)startForeground(ID,note,ServiceInfo.FOREGROUND_SERVICE_TYPE_CONNECTED_DEVICE);
        else startForeground(ID,note);
        if(a==null||!a.holding()){stopForeground(STOP_FOREGROUND_REMOVE);stopSelf();}
        return START_NOT_STICKY;
    }
    @Override public void onTaskRemoved(Intent rootIntent){
        ReplyAlerts a=owner.get();if(a!=null)a.disconnect();stopSelf();super.onTaskRemoved(rootIntent);
    }
    @Override public IBinder onBind(Intent i){return null;}
}
