package vn.umi.codexlink;

import android.app.Service;
import android.content.Intent;
import android.os.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.concurrent.*;
import java.util.concurrent.atomic.AtomicBoolean;

// A bound isolated service has neither the app's storage UID nor its network
// privileges. It accepts exactly one job and is never exported to other apps.
public final class TerminalService extends Service {
    private final AtomicBoolean used=new AtomicBoolean();
    private final ExecutorService worker=Executors.newSingleThreadExecutor();
    private final Handler main=new Handler(Looper.getMainLooper());
    private volatile java.lang.Process process;
    private volatile boolean closed,timedOut;
    static boolean valid(String value){
        return value!=null&&value.length()>0&&value.length()<=1200&&!value.trim().isEmpty()&&
            !java.util.regex.Pattern.compile("[\\p{Cc}\\p{Cf}\\p{Zl}\\p{Zp}]").matcher(value).find();
    }
    @Override public IBinder onBind(Intent intent){
        return new Messenger(new Handler(Looper.getMainLooper(),msg->{
            if(msg.what!=1||msg.replyTo==null||!used.compareAndSet(false,true))return true;
            final Messenger reply=msg.replyTo;
            final String command=msg.getData().getString("command","");
            worker.execute(()->execute(command,reply));
            return true;
        })).getBinder();
    }
    private void stopCommand(){
        java.lang.Process p=process;
        if(p!=null){p.destroyForcibly();try{p.getInputStream().close();}catch(IOException ignored){}}
    }
    private void execute(String command,Messenger reply){
        Bundle result=new Bundle();
        try{
            if(closed||!valid(command)||android.os.Process.myUid()==getApplicationInfo().uid||
                Build.VERSION.SDK_INT>=28&&!android.os.Process.isIsolated())throw new SecurityException();
            ProcessBuilder builder=new ProcessBuilder("/system/bin/sh","-c",command);
            builder.directory(new File("/"));builder.redirectErrorStream(true);builder.environment().clear();
            builder.environment().put("PATH","/system/bin:/system/xbin");
            process=builder.start();
            process.getOutputStream().close();
            if(closed){stopCommand();return;}
            main.postDelayed(()->{timedOut=true;stopCommand();},30000);
            StringBuilder output=new StringBuilder();
            boolean cut=false;
            try(Reader reader=new InputStreamReader(process.getInputStream(),StandardCharsets.UTF_8)){
                char[] buf=new char[2048];int n;
                while((n=reader.read(buf))>0){
                    int len=Math.min(n,32000-output.length());
                    if(len>0)output.append(buf,0,len);
                    if(len<n)cut=true;
                }
            }
            int code=process.waitFor();
            if(!timedOut){result.putInt("exitCode",code);result.putString("output",output.toString());result.putBoolean("cut",cut);}
        }catch(Exception e){result.putString("message","Android không cho chạy lệnh này trong tiến trình cách ly.");}
        finally{stopCommand();main.removeCallbacksAndMessages(null);}
        if(timedOut)result.putString("message","Dừng sau 30 giây.");
        Message done=Message.obtain(null,2);done.setData(result);
        try{if(!closed)reply.send(done);}catch(RemoteException ignored){}
    }
    @Override public void onDestroy(){
        closed=true;main.removeCallbacksAndMessages(null);stopCommand();worker.shutdownNow();super.onDestroy();
    }
}
