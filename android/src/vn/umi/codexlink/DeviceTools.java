package vn.umi.codexlink;

import android.app.*;
import android.content.*;
import android.net.Uri;
import android.os.*;
import android.provider.Settings;
import android.view.*;
import android.widget.*;
import android.graphics.Color;
import java.io.*;
import java.util.Locale;
import java.util.concurrent.*;
import org.json.JSONObject;

// Device-specific actions originate only in the local Activity. The network
// protocol has no route to request a root command or change a permission.
final class DeviceTools {
    private static final int UNLOCK=1574;
    private final MainActivity activity;
    private final SharedPreferences prefs;
    private final KeyguardManager lockScreen;
    private final Handler main=new Handler(Looper.getMainLooper());
    private final ExecutorService checks=Executors.newSingleThreadExecutor();
    private final View web;
    private final LinearLayout cover;
    private final boolean xiaomi;
    private volatile boolean closed,checking,blocking;
    private boolean prompt;
    private volatile String rootState="unknown",backgroundPolicy="",idle="";
    private boolean verifying;
    private String purpose="";
    private final BroadcastReceiver sleeping=new BroadcastReceiver(){
        @Override public void onReceive(Context c,Intent i){if(Intent.ACTION_SCREEN_OFF.equals(i.getAction())&&protect())seal();}
    };
    DeviceTools(MainActivity owner,FrameLayout frame,View webView){
        activity=owner;web=webView;
        prefs=owner.getSharedPreferences("link-v1",Context.MODE_PRIVATE);
        lockScreen=owner.getSystemService(KeyguardManager.class);
        String make=(Build.MANUFACTURER+" "+Build.BRAND).toLowerCase(Locale.ROOT);
        xiaomi=make.contains("xiaomi")||make.contains("redmi")||make.contains("poco");
        cover=new LinearLayout(owner);cover.setGravity(Gravity.CENTER);
        cover.setOrientation(LinearLayout.VERTICAL);cover.setBackgroundColor(Color.rgb(19,21,30));
        TextView title=new TextView(owner);title.setText("Umi Link");title.setTextSize(25);title.setTextColor(Color.WHITE);
        title.setPadding(0,0,0,42);cover.addView(title);
        Button unlock=new Button(owner);unlock.setText("Mở khóa ứng dụng");unlock.setAllCaps(false);
        unlock.setOnClickListener(v->verify("open"));cover.addView(unlock);
        cover.setVisibility(View.GONE);frame.addView(cover,new FrameLayout.LayoutParams(-1,-1));
        if(protect())seal();
        if(Build.VERSION.SDK_INT>=33)owner.registerReceiver(sleeping,new IntentFilter(Intent.ACTION_SCREEN_OFF),Context.RECEIVER_NOT_EXPORTED);
        else owner.registerReceiver(sleeping,new IntentFilter(Intent.ACTION_SCREEN_OFF));
    }
    boolean locked(){return blocking;}
    void privateScreen(boolean active){
        if(active||protect()||blocking)activity.getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
        else activity.getWindow().clearFlags(WindowManager.LayoutParams.FLAG_SECURE);
    }
    private boolean secure(){return lockScreen!=null&&lockScreen.isDeviceSecure();}
    private boolean protect(){return prefs.getBoolean("protect-app",false);}
    private void seal(){
        if(!blocking&&!verifying)prompt=true;
        blocking=true;web.setVisibility(View.INVISIBLE);cover.setVisibility(View.VISIBLE);
        activity.lockChanged();
        activity.getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
    }
    private void reveal(){
        blocking=false;prompt=false;cover.setVisibility(View.GONE);web.setVisibility(View.VISIBLE);
        activity.lockChanged();
        if(!protect())activity.getWindow().clearFlags(WindowManager.LayoutParams.FLAG_SECURE);
    }
    void hidden(){if(protect())seal();}
    void resumed(){
        if(locked()&&prompt&&!verifying)main.post(()->{
            if(!closed&&locked()&&prompt&&!verifying){prompt=false;verify("open");}
        });
        state();
    }
    private void verify(String action){
        if(verifying||closed)return;
        if(!secure()){
            if(locked())new AlertDialog.Builder(activity).setTitle("Cần khóa màn hình")
                .setMessage("Thiết lập mã khóa Android để tiếp tục.").setPositiveButton("Cài đặt",(d,w)->open("lock"))
                .setNegativeButton("Đóng",null).show();
            else toast("Thiết lập mã khóa Android trước.");
            return;
        }
        try{
            Intent consent=lockScreen.createConfirmDeviceCredentialIntent("Umi Link",
                "enable".equals(action)?"Bật khóa ứng dụng":"disable".equals(action)?"Tắt khóa ứng dụng":"Mở khóa ứng dụng");
            if(consent==null){toast("Không mở được xác minh Android.");return;}
            purpose=action;verifying=true;activity.startActivityForResult(consent,UNLOCK);
        }catch(RuntimeException e){verifying=false;toast("Không mở được xác minh Android.");}
    }
    boolean result(int request,int code){
        if(request!=UNLOCK)return false;
        if(!verifying)return true;
        verifying=false;prompt=false;
        String task=purpose;purpose="";
        if(code==Activity.RESULT_OK&&secure()){
            if(!"open".equals(task))prefs.edit().putBoolean("protect-app","enable".equals(task)).apply();
            if(protect())activity.getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
            reveal();
        }
        state();return true;
    }
    private void toast(String text){activity.emit(Link.obj("kind","toast","message",text).toString());}
    void state(){
        if(closed)return;
        try{
            boolean unrestricted=activity.getSystemService(PowerManager.class).isIgnoringBatteryOptimizations(activity.getPackageName());
            boolean restricted=Build.VERSION.SDK_INT>=28&&activity.getSystemService(ActivityManager.class).isBackgroundRestricted();
            activity.emit(Link.obj("kind","deviceStatus","android",Build.VERSION.RELEASE,"xiaomi",xiaomi,"secure",secure(),
                "battery",unrestricted,"restricted",restricted,"touch",TouchService.available(),"casting",CastService.active(),
                "appLock",protect(),"root",checking?"checking":rootState,"backgroundPolicy",backgroundPolicy,"idle",idle).toString());
        }catch(RuntimeException ignored){}
    }
    private Intent details(){return new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS,Uri.parse("package:"+activity.getPackageName()));}
    private void open(String target){
        Intent intent;
        switch(target){
            case "touch":intent=new Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS);break;
            case "battery":intent=new Intent(Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS);break;
            case "details":intent=details();break;
            case "lock":intent=new Intent(Settings.ACTION_SECURITY_SETTINGS);break;
            case "autoStart":
                if(!xiaomi)return;
                intent=new Intent().setComponent(new ComponentName("com.miui.securitycenter",
                    "com.miui.permcenter.autostart.AutoStartManagementActivity"));break;
            default:return;
        }
        try{activity.startActivity(intent);}
        catch(RuntimeException e){
            try{activity.startActivity(details());toast("Mở mục Pin hoặc Tự khởi chạy trong thông tin ứng dụng.");}
            catch(RuntimeException ignored){toast("Hãy mở Cài đặt Android.");}
        }
    }
    void handle(JSONObject msg){
        if(closed||locked()||!activity.hasWindowFocus())return;
        if(CastService.active()&&!"status".equals(msg.optString("action"))){
            toast("Dừng chiếu màn hình trước khi thay đổi quyền hoặc kiểm tra root.");return;
        }
        switch(msg.optString("action")){
            case "appLock":verify(protect()?"disable":"enable");break;
            case "status":state();break;
            case "checkRoot":
                if(checking)return;
                new AlertDialog.Builder(activity).setTitle("Đọc trạng thái nền bằng root?")
                    .setMessage("Chỉ kiểm tra quyền root, giới hạn nền của Umi Link và chế độ ngủ. Không sửa cài đặt. Trình quản lý root có thể hỏi bạn một lần nữa.")
                    .setPositiveButton("Kiểm tra",(d,w)->checkRoot()).setNegativeButton("Hủy",null).show();
                break;
            default:open(msg.optString("action"));
        }
    }
    private void checkRoot(){
        if(closed||checking||locked()||CastService.active()||!activity.isInteractive())return;
        checking=true;state();
        checks.execute(()->{
            // Fixed read-only queries, no input from a message, URL, or PC.
            java.lang.Process task=null;
            try{
                task=new ProcessBuilder("su","-c","id -u; cmd appops get vn.umi.codexlink RUN_ANY_IN_BACKGROUND; dumpsys deviceidle get deep")
                    .redirectErrorStream(true).start();
                if(!task.waitFor(20,TimeUnit.SECONDS))throw new IOException();
                try(BufferedReader in=new BufferedReader(new InputStreamReader(task.getInputStream()))){
                    boolean root=false;String policy="default",sleep="unknown";
                    for(int n=0;n<24;n++){
                        String line=in.readLine();if(line==null)break;line=line.trim();
                        if("0".equals(line))root=true;
                        if(line.contains("RUN_ANY_IN_BACKGROUND:")){
                            if(line.contains("allow"))policy="allow";
                            else if(line.contains("ignore")||line.contains("deny"))policy="restricted";
                        }
                        if(line.matches("ACTIVE|INACTIVE|IDLE|IDLE_MAINTENANCE|IDLE_PENDING|SENSING|LOCATING"))sleep=line;
                    }
                    rootState=root?"granted":"denied";backgroundPolicy=root?policy:"";idle=root?sleep:"";
                }
            }catch(Exception e){rootState="unavailable";backgroundPolicy="";idle="";}
            finally{
                if(task!=null&&task.isAlive())task.destroyForcibly();
                checking=false;if(!closed)main.post(this::state);
            }
        });
    }
    void destroy(){
        closed=true;main.removeCallbacksAndMessages(null);checks.shutdownNow();
        try{activity.unregisterReceiver(sleeping);}catch(RuntimeException ignored){}
    }
}
