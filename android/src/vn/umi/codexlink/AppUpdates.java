package vn.umi.codexlink;

import android.app.DownloadManager;
import android.app.Activity;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.*;
import android.content.pm.*;
import android.net.Uri;
import android.os.*;
import android.provider.MediaStore;
import java.io.*;
import java.net.URL;
import javax.net.ssl.HttpsURLConnection;
import java.nio.charset.StandardCharsets;
import java.security.*;
import java.util.Arrays;
import java.util.concurrent.*;
import java.util.concurrent.atomic.AtomicBoolean;
import org.json.JSONException;

final class AppUpdates {
    private static final String APK="application/vnd.android.package-archive";
    private static final int SAVE=1586;
    private final MainActivity owner;
    private final SharedPreferences prefs;
    private final DataBudget budget;
    private final ScheduledExecutorService worker=Executors.newSingleThreadScheduledExecutor();
    private final UpdateClock clock=new UpdateClock();
    private ScheduledFuture<?> alarm;
    private final NotificationManager notifications;
    private static final String CHANNEL="umi.link.updates.v1",OPEN="vn.umi.codexlink.UPDATES";
    private static final int UPDATE_ID=7174;
    private volatile boolean notice,requested;
    private final AtomicBoolean busy=new AtomicBoolean();
    private final PackageInfo installed;
    private volatile File cache;
    private volatile HttpsURLConnection connection;
    private volatile boolean stopped;
    private volatile String phase="idle",error="",filename="";
    private volatile int progress;
    private volatile long checked;
    private volatile ReleaseManifest available;
    private static int flags(){return Build.VERSION.SDK_INT>=28?PackageManager.GET_SIGNING_CERTIFICATES:PackageManager.GET_SIGNATURES;}
    AppUpdates(MainActivity activity,DataBudget data){
        budget=data;
        owner=activity;prefs=owner.getSharedPreferences("link-v1",Context.MODE_PRIVATE);
        notifications=owner.getSystemService(NotificationManager.class);
        NotificationChannel updates=new NotificationChannel(CHANNEL,"Bản cập nhật Umi Link",NotificationManager.IMPORTANCE_DEFAULT);
        updates.setDescription("Khi có phiên bản mới đã xác minh trên GitHub.");
        notifications.createNotificationChannel(updates);
        try{installed=owner.getPackageManager().getPackageInfo(owner.getPackageName(),flags());}
        catch(PackageManager.NameNotFoundException e){throw new IllegalStateException(e);}
        if(Build.VERSION.SDK_INT>=29&&prefs.getLong("download-cleanup",0)<versionCode(installed)){
            worker.execute(()->{
                if(pruneDownloads(owner,-1,versionCode(installed)))
                    prefs.edit().putLong("download-cleanup",versionCode(installed)).apply();
            });
        }
    }
    private boolean automatic(){return prefs.getBoolean("auto-update-check",true);}
    private boolean skipped(ReleaseManifest data){return data!=null&&data.code==prefs.getLong("skip-update-code",0);}
    void tap(Intent intent){
        if(intent==null||!OPEN.equals(intent.getAction()))return;
        requested=true;
        if(owner.bridgeReady()&&owner.isInteractive())publish();
    }
    private boolean canNotify(){
        NotificationChannel channel=notifications.getNotificationChannel(CHANNEL);
        return notifications.areNotificationsEnabled()&&channel!=null&&channel.getImportance()!=NotificationManager.IMPORTANCE_NONE;
    }
    private void announce(ReleaseManifest version){
        owner.runOnUiThread(()->{
            if(stopped||!notice||available!=version||!automatic()||skipped(version)||!canNotify()||owner.isInteractive())return;
            Intent show=new Intent(owner,MainActivity.class).setAction(OPEN)
                .addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP|Intent.FLAG_ACTIVITY_SINGLE_TOP);
            PendingIntent tap=PendingIntent.getActivity(owner,UPDATE_ID,show,PendingIntent.FLAG_UPDATE_CURRENT|PendingIntent.FLAG_IMMUTABLE);
            int icon=owner.getResources().getIdentifier("ic_reply_notice","drawable",owner.getPackageName());
            try{
                notifications.notify(UPDATE_ID,new Notification.Builder(owner,CHANNEL).setSmallIcon(icon)
                    .setContentTitle("Đã có Umi Link "+version.version).setContentText("Chạm để xem bản cập nhật cho Android.")
                    .setContentIntent(tap).setCategory(Notification.CATEGORY_STATUS).setOnlyAlertOnce(true).setAutoCancel(true).build());
            }catch(RuntimeException ignored){}
        });
    }
    private void publish(){
        if(stopped)return;
        ReleaseManifest data=available;
        owner.emit(Link.obj("kind","appUpdate","current",installed.versionName,"auto",automatic(),"phase",phase,
            "message",error,"progress",progress,"latest",data==null?"":data.version,"size",data==null?0:data.size,
            "checkedAt",checked,"file",filename,"notice",notice,"skipped",skipped(data),"open",requested,
            "canNotify",canNotify()).toString());
    }
    private void state(String name,String text,int step){phase=name;error=text;progress=step;publish();}
    private void discard(){
        File file=cache;cache=null;
        StorageMaintenance.discard(file);
    }
    private void fail(String message){discard();state("error",message,0);}
    private void open(Intent intent){
        try{owner.startActivity(intent);}
        catch(RuntimeException e){owner.emit(Link.obj("kind","toast","message","Hãy mở thư mục Tải xuống bằng ứng dụng Tệp.").toString());}
    }
    // A single timer survives WebView reloads, repeated onResume and USB handoffs.
    // Close stops it. No service is started just to poll GitHub.
    private synchronized void watch(){
        if(alarm!=null)alarm.cancel(false);
        alarm=null;
        if(stopped||!automatic())return;
        long remaining=clock.remaining(SystemClock.elapsedRealtime());
        if(remaining==0&&!busy.get()&&!budget.paused()&&!budget.offline()){
            request("background",false);
            remaining=clock.remaining(SystemClock.elapsedRealtime());
        }
        if(!stopped)alarm=worker.schedule(this::watch,remaining>0?remaining:60000,TimeUnit.MILLISECONDS);
    }
    void request(String action,boolean value){request(action,value,"");}
    void request(String action,boolean value,String version){
        if(stopped)return;
        if("auto".equals(action)){
            prefs.edit().putBoolean("auto-update-check",value).apply();
            if(!value){notice=false;notifications.cancel(UPDATE_ID);}
            publish();watch();return;
        }
        if("watch".equals(action)){publish();watch();return;}
        if("opened".equals(action)){requested=false;notifications.cancel(UPDATE_ID);publish();return;}
        if("skip".equals(action)||"unskip".equals(action)||"later".equals(action)){
            ReleaseManifest data=available;
            if(data==null||!"available".equals(phase)||!data.version.equals(version))return;
            if(!"later".equals(action))prefs.edit().putLong("skip-update-code","skip".equals(action)?data.code:0L).apply();
            notice=false;notifications.cancel(UPDATE_ID);publish();return;
        }
        if("open".equals(action)){open(new Intent(Intent.ACTION_VIEW,Uri.parse(ReleaseManifest.RELEASES+"/latest")));return;}
        if("downloads".equals(action)){open(new Intent(DownloadManager.ACTION_VIEW_DOWNLOADS));return;}
        boolean background="background".equals(action),check=background||"check".equals(action);
        if((!check&&!"download".equals(action))||!busy.compareAndSet(false,true))return;
        if(check&&!clock.begin(SystemClock.elapsedRealtime(),background)){busy.set(false);return;}
        worker.execute(()->{
            try{
                if(check)check(background);
                else if(available!=null&&available.code>versionCode(installed))download(available);
            }catch(GeneralSecurityException|JSONException|IllegalArgumentException e){fail("Không xác minh được bản phát hành. Đã chặn cập nhật.");}
            catch(DataBudget.Limit e){fail("Đã dừng cập nhật. Kiểm tra ngân sách dữ liệu di động hoặc dùng Wi-Fi không tính phí.");}
            catch(IOException e){fail("Chưa thể tải từ GitHub. Hãy kiểm tra mạng và dung lượng trống.");}
            catch(Exception e){fail("Không thể hoàn tất bản cập nhật. Vui lòng thử lại.");}
            finally{if(!"saving".equals(phase))busy.set(false);}
        });
    }
    private String publicKey()throws IOException{
        try(BufferedReader reader=new BufferedReader(new InputStreamReader(owner.getAssets().open("update-key.txt"),StandardCharsets.US_ASCII))){
            return reader.readLine().trim();
        }
    }
    private static long versionCode(PackageInfo pkg){return Build.VERSION.SDK_INT>=28?pkg.getLongVersionCode():pkg.versionCode;}
    private void check(boolean background)throws Exception{
        boolean saved="saved".equals(phase);
        ReleaseManifest previous=available;
        discard();notice=false;state("checking","",0);
        ByteArrayOutputStream data=new ByteArrayOutputStream();
        fetch(ReleaseManifest.LATEST,data,ReleaseManifest.LIMIT,false);
        ReleaseManifest update=ReleaseManifest.verify(data.toByteArray(),publicKey());
        if(update.code<versionCode(installed))throw new GeneralSecurityException();
        boolean newer=update.code>versionCode(installed);
        if(stopped)return;
        available=update;checked=System.currentTimeMillis();
        if(background&&saved&&previous!=null&&previous.code==update.code){state("saved","",100);return;}
        filename="";
        notice=background&&automatic()&&newer&&!skipped(update);
        if(!notice)notifications.cancel(UPDATE_ID);
        state(newer?"available":"current","",0);
        if(notice)announce(update);
    }
    private static android.content.pm.Signature[] signatures(PackageInfo pkg){
        if(Build.VERSION.SDK_INT>=28)return pkg.signingInfo==null?null:pkg.signingInfo.getApkContentsSigners();
        return pkg.signatures;
    }
    private void verifyFile(ReleaseManifest update)throws Exception{
        if(cache.length()!=update.size||update.code<=versionCode(installed))throw new GeneralSecurityException();
        MessageDigest digest=MessageDigest.getInstance("SHA-256");
        try(InputStream input=new FileInputStream(cache)){
            byte[] block=new byte[32768];int n;
            while((n=input.read(block))!=-1)digest.update(block,0,n);
        }
        StringBuilder hex=new StringBuilder(64);
        for(byte b:digest.digest())hex.append(Character.forDigit((b>>>4)&15,16)).append(Character.forDigit(b&15,16));
        if(!update.sha.contentEquals(hex))throw new GeneralSecurityException();
        PackageInfo apk=owner.getPackageManager().getPackageArchiveInfo(cache.getPath(),flags());
        android.content.pm.Signature[] current=signatures(installed);
        if(apk==null||!owner.getPackageName().equals(apk.packageName)||versionCode(apk)!=update.code||!update.version.equals(apk.versionName)||
            current==null||current.length==0||!Arrays.equals(current,signatures(apk)))throw new GeneralSecurityException();
    }
    private void download(ReleaseManifest update)throws Exception{
        notice=false;notifications.cancel(UPDATE_ID);
        cache=StorageMaintenance.reserve(owner.getCacheDir());
        state("downloading","",0);
        try(FileOutputStream output=new FileOutputStream(cache)){fetch(update.download(),output,update.size,true);output.getFD().sync();}
        state("verifying","",100);verifyFile(update);
        if(stopped)throw new InterruptedIOException();
        filename="UmiLink-"+update.version+".apk";
        if(Build.VERSION.SDK_INT>=29){
            ContentValues values=new ContentValues();
            values.put(MediaStore.Downloads.DISPLAY_NAME,filename);
            values.put(MediaStore.Downloads.MIME_TYPE,APK);
            values.put(MediaStore.Downloads.RELATIVE_PATH,Environment.DIRECTORY_DOWNLOADS);
            values.put(MediaStore.Downloads.IS_PENDING,1);
            ContentResolver resolver=owner.getContentResolver();
            Uri uri=resolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI,values);
            if(uri==null)throw new IOException();
            boolean complete=false;
            try{
                save(uri);
                values.clear();values.put(MediaStore.Downloads.IS_PENDING,0);
                if(resolver.update(uri,values,null,null)!=1)throw new IOException();
                complete=true;
                pruneDownloads(owner,ContentUris.parseId(uri),update.code);
                try(android.database.Cursor c=resolver.query(uri,new String[]{MediaStore.Downloads.DISPLAY_NAME},null,null,null)){
                    if(c!=null&&c.moveToFirst()&&c.getString(0)!=null)filename=c.getString(0);
                }catch(RuntimeException ignored){}
            }finally{if(!complete)resolver.delete(uri,null,null);}
            state("saved","",100);
        }else{
            state("saving","",100);
            owner.runOnUiThread(()->{
                if(stopped)return;
                try{
                    if(!owner.isInteractive())throw new IllegalStateException();
                    owner.startActivityForResult(new Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE)
                        .setType(APK).putExtra(Intent.EXTRA_TITLE,filename),SAVE);
                }catch(RuntimeException e){busy.set(false);fail("Mở ứng dụng để chọn nơi lưu APK.");}
            });
        }
    }
    boolean result(int request,int result,Intent data){
        if(request!=SAVE)return false;
        if(stopped||!"saving".equals(phase))return true;
        Uri uri=data==null?null:data.getData();
        if(result!=Activity.RESULT_OK||uri==null||!"content".equals(uri.getScheme())){
            discard();busy.set(false);state("available","",0);return true;
        }
        worker.execute(()->{
            try{verifyFile(available);save(uri);state("saved","",100);}
            catch(Exception e){fail("Không thể lưu tệp cài đặt đã xác minh.");}
            finally{busy.set(false);}
        });
        return true;
    }
    private void save(Uri destination)throws IOException{
        try(InputStream in=new FileInputStream(cache);OutputStream out=owner.getContentResolver().openOutputStream(destination,"w")){
            if(out==null)throw new IOException();
            byte[] data=new byte[65536];int n;
            while((n=in.read(data))!=-1){if(stopped)throw new InterruptedIOException();out.write(data,0,n);}
            out.flush();
        }finally{discard();}
    }
    // Only the updater's completed, versioned APKs in the standard Downloads
    // folder qualify. Never request broad storage access or remove browser files.
    static boolean pruneDownloads(Context owner,long keep,long version){
        if(Build.VERSION.SDK_INT<29||Thread.currentThread().isInterrupted())return false;
        ContentResolver resolver=owner.getContentResolver();
        String app=owner.getPackageName(),folder=Environment.DIRECTORY_DOWNLOADS+"/";
        String[] columns={MediaStore.Downloads._ID,MediaStore.Downloads.DISPLAY_NAME,
            MediaStore.Downloads.OWNER_PACKAGE_NAME,MediaStore.Downloads.RELATIVE_PATH,
            MediaStore.Downloads.MIME_TYPE,MediaStore.Downloads.IS_PENDING};
        String filter=columns[2]+" = ? AND "+columns[3]+" = ? AND "+columns[4]+" = ? AND "+columns[5]+" = 0 AND "+columns[1];
        Uri downloads=MediaStore.Downloads.EXTERNAL_CONTENT_URI;
        boolean complete=true;
        try(android.database.Cursor c=resolver.query(downloads,columns,filter+" LIKE ?",new String[]{app,folder,APK,"UmiLink-%.apk"},null)){
            if(c==null)return false;
            while(c.moveToNext()){
                if(Thread.currentThread().isInterrupted())return false;
                long id=c.getLong(0);String name=c.getString(1);
                if(!StorageMaintenance.obsolete(app,c.getString(2),c.getString(3),c.getString(4),name,c.getInt(5),id,keep,version))continue;
                try{
                    // Recheck ownership and the exact name at deletion time too.
                    if(resolver.delete(ContentUris.withAppendedId(downloads,id),filter+" = ?",new String[]{app,folder,APK,name})!=1)
                        complete=false;
                }catch(RuntimeException ignored){complete=false;}
            }
            return complete;
        }catch(RuntimeException ignored){return false;}
    }
    private void fetch(String address,OutputStream output,int limit,boolean file)throws Exception{
        URL url=new URL(address);
        long until=SystemClock.elapsedRealtime()+(file?240000:25000);
        for(int i=0;i<6;i++){
            if(!ReleaseManifest.trusted(url))throw new GeneralSecurityException();
            if(stopped||SystemClock.elapsedRealtime()>until)throw new InterruptedIOException();
            budget.connection(false);
            if(file&&!budget.fits((long)limit+limit/32+MonthlyUsage.MIN_SESSION))throw new DataBudget.Limit();
            HttpsURLConnection conn=(HttpsURLConnection)url.openConnection();
            try{
                connection=conn;
                conn.setInstanceFollowRedirects(false);conn.setUseCaches(false);
                conn.setConnectTimeout(12000);conn.setReadTimeout(18000);
                conn.setRequestProperty("User-Agent","UmiLink-Updater/1");conn.setRequestProperty("Accept-Encoding","identity");
                int status=conn.getResponseCode();
                if(status==301||status==302||status==303||status==307||status==308){
                    String next=conn.getHeaderField("Location");
                    if(next==null)throw new GeneralSecurityException();
                    url=new URL(url,next);continue;
                }
                if(status!=200)throw new IOException();
                if(conn.getContentLengthLong()>limit)throw new GeneralSecurityException();
                try(InputStream in=conn.getInputStream()){
                    byte[] block=new byte[MonthlyUsage.READ_BLOCK];int n,total=0,last=-1;
                    while((n=in.read(block))!=-1){
                        if(stopped||SystemClock.elapsedRealtime()>until)throw new InterruptedIOException();
                        budget.received(n+(total+n)/48-total/48,file&&total+n<limit);
                        if((total+=n)>limit)throw new GeneralSecurityException();
                        output.write(block,0,n);
                        if(file){int percent=(int)(100L*total/limit);if(last!=percent){state("downloading","",percent);last=percent;}}
                    }
                }
                return;
            }finally{connection=null;conn.disconnect();}
        }
        throw new GeneralSecurityException();
    }
    synchronized void close(){
        stopped=true;worker.shutdownNow();
        if("saving".equals(phase))discard();
        HttpsURLConnection conn=connection;
        if(conn!=null)new Thread(conn::disconnect,"update-close").start();
    }
}
