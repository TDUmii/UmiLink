package vn.umi.codexlink;

import android.app.usage.StorageStats;
import android.app.usage.StorageStatsManager;
import android.content.Context;
import android.os.*;
import android.os.storage.StorageManager;
import android.webkit.WebView;
import java.io.*;
import java.util.UUID;
import java.util.concurrent.*;
import org.json.JSONObject;

/** Serializes disk work away from the UI and the network receive path. */
final class AppStorage {
    private final MainActivity owner;
    private final WebView web;
    private final Handler ui=new Handler(Looper.getMainLooper());
    private final ScheduledExecutorService worker=Executors.newSingleThreadScheduledExecutor();
    private volatile boolean closed;
    private boolean running,queuedStatus,queuedClean;
    private long last;
    private final Runnable timer=()->request("auto");

    AppStorage(MainActivity activity,WebView view){
        owner=activity;web=view;
    }
    // All public entry points run on the main looper. There is no alarm or wake lock.
    void resume(){
        if(last==0||SystemClock.elapsedRealtime()-last>=StorageMaintenance.SWEEP_INTERVAL)request("auto");
    }
    void request(String action){
        if(closed)return;
        boolean manual="clean".equals(action),automatic="auto".equals(action);
        if(!automatic&&(!owner.isInteractive()||(!manual&&!"status".equals(action))))return;
        if(running){queuedClean|=manual;queuedStatus|=!automatic;return;}
        running=true;
        if(automatic||manual){
            last=SystemClock.elapsedRealtime();
            ui.removeCallbacks(timer);
            ui.postDelayed(timer,StorageMaintenance.SWEEP_INTERVAL);
        }
        worker.execute(()->{
            try{
                File root=owner.getCacheDir();
                StorageMaintenance.Snapshot before=automatic||manual?StorageMaintenance.sweep(root,manual):StorageMaintenance.inspect(root);
                if(manual||automatic&&before.bytes>StorageMaintenance.SOFT_LIMIT){
                    ui.post(()->{
                        if(closed)return;
                        try{web.clearCache(true);}catch(RuntimeException e){before.incomplete=true;}
                        // Chromium clears the backing cache asynchronously.
                        worker.schedule(()->finish(root,before,manual,true),650,TimeUnit.MILLISECONDS);
                    });
                }else finish(root,before,false,automatic);
            }catch(IOException|RuntimeException e){failed();}
        });
    }
    private void finish(File root,StorageMaintenance.Snapshot before,boolean manual,boolean remeasure){
        if(closed)return;
        try{
            StorageMaintenance.Snapshot after=remeasure?StorageMaintenance.inspect(root):before;
            long total=-1;
            try{
                Context app=owner.getApplicationContext();
                UUID volume=app.getSystemService(StorageManager.class).getUuidForPath(app.getDataDir());
                StorageStats s=app.getSystemService(StorageStatsManager.class).queryStatsForPackage(
                    volume,app.getPackageName(),android.os.Process.myUserHandle());
                total=s.getAppBytes()+s.getDataBytes(); // getDataBytes already includes cache.
            }catch(Exception ignored){} // Some manufacturers omit per-package statistics.
            complete(Link.obj("kind","storage","bytes",after.bytes,"total",total,
                "limit",StorageMaintenance.SOFT_LIMIT,"manual",manual,
                "cleaned",Math.max(0,before.bytes-after.bytes),"partial",before.incomplete||after.incomplete));
        }catch(IOException|RuntimeException e){failed();}
    }
    private void failed(){complete(Link.obj("kind","storage","error","Chưa đo được bộ nhớ. Hãy thử lại."));}
    private void complete(JSONObject packet){
        ui.post(()->{
            if(closed)return;
            running=false;
            if(owner.isInteractive())owner.emit(packet.toString());
            boolean next=queuedClean,refresh=queuedStatus;
            queuedClean=queuedStatus=false;
            if(next||refresh)request(next?"clean":"status");
        });
    }
    void close(){closed=true;ui.removeCallbacksAndMessages(null);worker.shutdownNow();}
}
