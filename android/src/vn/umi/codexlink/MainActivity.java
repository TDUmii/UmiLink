package vn.umi.codexlink;

import android.app.Activity;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.IntentFilter;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.media.projection.MediaProjectionManager;
import android.graphics.Color;
import android.net.Uri;
import android.os.*;
import android.view.*;
import android.webkit.*;
import android.widget.FrameLayout;
import org.json.*;
import java.io.*;
import java.util.*;
import java.util.concurrent.*;

public final class MainActivity extends Activity {
    static final String ORIGIN = "https://umi.invalid/";
    private WebView view;
    private ReplyAlerts alerts;
    private boolean visible,deskFull;
    private volatile boolean resumed;
    private int savedDecor,savedBars;
    private Link link;
    private PowerAuth powerAuth;
    private PhoneTerminal terminal;
    private DeviceTools deviceTools;
    private AppUpdates updates;
    private final Handler ui=new Handler(Looper.getMainLooper());
    private final ExecutorService control=Executors.newSingleThreadExecutor();
    private volatile boolean ready,dead;
    private AppStorage storage;
    private String projecting="",castQuality="";
    private final Runnable pause=this::pauseIfHidden;
    boolean bridgeReady(){return ready&&!dead;}
    void pauseIfHidden(){if(!visible&&link!=null&&!CastService.active()&&projecting.isEmpty()&&!alerts.holding())link.foreground(false);}
    void disconnectLink(){if(link!=null&&!dead)control.execute(()->link.action(Link.obj("op","disconnect")));}
    @Override protected void onNewIntent(Intent intent){super.onNewIntent(intent);setIntent(intent);if(alerts!=null)alerts.tap(intent);}
    private boolean castControl;
    private String imageRequest="",voiceRequest="";
    private void askVoice(String rid){
        if(!voiceRequest.isEmpty()||dead||!hasWindowFocus())return;
        try{
            voiceRequest=rid;
            Intent voiceIntent=new Intent(android.speech.RecognizerIntent.ACTION_RECOGNIZE_SPEECH);
            voiceIntent.putExtra(android.speech.RecognizerIntent.EXTRA_LANGUAGE_MODEL,android.speech.RecognizerIntent.LANGUAGE_MODEL_FREE_FORM);
            voiceIntent.putExtra(android.speech.RecognizerIntent.EXTRA_LANGUAGE,"vi-VN");
            voiceIntent.putExtra(android.speech.RecognizerIntent.EXTRA_PREFER_OFFLINE,true);
            voiceIntent.putExtra(android.speech.RecognizerIntent.EXTRA_MAX_RESULTS,1);
            voiceIntent.putExtra(android.speech.RecognizerIntent.EXTRA_PROMPT,"Đọc yêu cầu cho Codex");
            startActivityForResult(voiceIntent,90);
        }catch(RuntimeException ex){
            voiceRequest="";
            emit(Link.obj("kind","dictated","rid",rid,"error","Điện thoại chưa có trình nhận giọng nói. Hãy thử mic trên bàn phím.").toString());
        }
    }
    private final ExecutorService photos=Executors.newSingleThreadExecutor();
    private void askProjection(JSONObject p){
        if(dead||link==null||CastService.active()||!projecting.isEmpty()||!hasWindowFocus())return;
        String token=p.optString("session");
        if(token.isEmpty()||!link.acceptCast(token))return;
        projecting=token;castQuality=p.optString("quality","balance");castControl=p.optBoolean("control")&&TouchService.available();
        if(Build.VERSION.SDK_INT>=33&&checkSelfPermission(android.Manifest.permission.POST_NOTIFICATIONS)!=PackageManager.PERMISSION_GRANTED)
            requestPermissions(new String[]{android.Manifest.permission.POST_NOTIFICATIONS},87);
        else captureConsent();
    }
    private void captureConsent(){
        if(projecting.isEmpty()||!link.castActive(projecting)){projecting="";return;}
        MediaProjectionManager manager=getSystemService(MediaProjectionManager.class);
        Intent consent=manager.createScreenCaptureIntent();
        startActivityForResult(consent,88);
    }
    @Override public void onRequestPermissionsResult(int requestCode,String[] permissions,int[] results){
        super.onRequestPermissionsResult(requestCode,permissions,results);
        if(requestCode==87)captureConsent();
        if(alerts!=null)alerts.permission(requestCode);
    }
    @Override protected void onActivityResult(int request,int result,Intent data){
        super.onActivityResult(request,result,data);
        if(updates!=null&&updates.result(request,result,data))return;
        if(deviceTools!=null&&deviceTools.result(request,result))return;
        if(request==PowerAuth.REQUEST){if(powerAuth!=null)powerAuth.finish(result==RESULT_OK);return;}
        if(request==90){
            String rid=voiceRequest;voiceRequest="";
            ArrayList<String> values=result==RESULT_OK&&data!=null?data.getStringArrayListExtra(android.speech.RecognizerIntent.EXTRA_RESULTS):null;
            String text=values==null||values.isEmpty()?"":values.get(0);
            emit(Link.obj("kind","dictated","rid",rid,"text",text).toString());
            return;
        }
        if(request==89){
            String rid=imageRequest;imageRequest="";
            if(result!=RESULT_OK||data==null){emit(Link.obj("kind","photo","rid",rid,"cancelled",true).toString());return;}
            Uri picked=data.getData();
            photos.execute(()->{
                try{emit(Link.obj("kind","photo","rid",rid,"data",Photo.load(getContentResolver(),picked)).toString());}
                catch(Exception|OutOfMemoryError e){emit(Link.obj("kind","photo","rid",rid,"error","Không đọc được ảnh. Hãy chọn tệp JPG, PNG hoặc WebP.").toString());}
            });
            return;
        }
        if(request!=88||projecting.isEmpty())return;
        String token=projecting;projecting="";
        if(result!=RESULT_OK||data==null||!link.castActive(token)){link.castEnded(token,"Đã hủy chia sẻ màn hình.");return;}
        CastService.prepare(link);
        try{startForegroundService(new Intent(this,CastService.class).putExtra("session",token).putExtra("grant",data)
            .putExtra("profile",castQuality).putExtra("control",castControl));}
        catch(RuntimeException e){link.castEnded(token,"Không khởi động được dịch vụ chiếu.");}
    }
    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        getWindow().setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        FrameLayout frame=new FrameLayout(this);
        frame.setBackgroundColor(Color.rgb(19,21,30));
        if (Build.VERSION.SDK_INT>=35) frame.setOnApplyWindowInsetsListener((v,i)->{
            android.graphics.Insets b=i.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout()|WindowInsets.Type.ime());
            v.setPadding(b.left,b.top,b.right,b.bottom); return WindowInsets.CONSUMED;
        });
        view=new WebView(this);
        frame.addView(view,new FrameLayout.LayoutParams(-1,-1));setContentView(frame);
        view.setBackgroundColor(Color.rgb(19,21,30));
        WebSettings s=view.getSettings();s.setJavaScriptEnabled(true);s.setDomStorageEnabled(true);
        s.setAllowFileAccess(false);s.setAllowContentAccess(false);s.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        s.setJavaScriptCanOpenWindowsAutomatically(false);s.setSupportMultipleWindows(false);
        s.setCacheMode(WebSettings.LOAD_NO_CACHE);s.setBuiltInZoomControls(false);s.setDisplayZoomControls(false);
        s.setTextZoom(100);view.setOverScrollMode(View.OVER_SCROLL_NEVER);
        view.setWebViewClient(new WebViewClient(){
            @Override public boolean shouldOverrideUrlLoading(WebView w,WebResourceRequest r){return true;}
            @Override public WebResourceResponse shouldInterceptRequest(WebView w,WebResourceRequest r) {
                String path=r.getUrl().toString();
                if (path.startsWith(ORIGIN)) {
                    String file=path.substring(ORIGIN.length());
                    if(file.startsWith("media/")&&link!=null){
                        WebResourceResponse reply=link.media.resource(file,r.getMethod(),r.getRequestHeaders());
                        if(reply!=null)return reply;
                    }
                    if(file.isEmpty())file="index.html";
                    if (file.matches("[a-zA-Z0-9_.-]+")&&!file.contains("..")) try {
                        String mime=file.endsWith(".js")?"text/javascript":file.endsWith(".css")?"text/css":
                            file.endsWith(".svg")?"image/svg+xml":file.endsWith(".woff2")?"font/woff2":file.endsWith(".png")?"image/png":"text/html";
                        return new WebResourceResponse(mime,"UTF-8",200,"OK",Collections.singletonMap("Cache-Control","no-store"),getAssets().open(file));
                    } catch (IOException ignored) {}
                }
                return new WebResourceResponse("text/plain","UTF-8",403,"Forbidden",null,new ByteArrayInputStream(new byte[0]));
            }
        });
        deviceTools=new DeviceTools(this,frame,view);
        storage=new AppStorage(this,view);
        alerts=new ReplyAlerts(this);
        powerAuth=new PowerAuth(this);
        link=new Link(this,this::emit,alerts::packet,(session,msg)->ui.post(()->{if(!dead&&!deviceTools.locked()&&visible)powerAuth.request(link,session,msg);}),
            (session,msg)->ui.post(()->{if(!dead&&terminal!=null){if(msg==null)terminal.check();else terminal.receive(session,msg);}}));
        updates=new AppUpdates(this,link.budget);
        terminal=new PhoneTerminal(this,link);
        alerts.tap(getIntent());
        view.addJavascriptInterface(new Native(),"UmiAndroid");
        view.loadUrl(ORIGIN);
    }
    void emit(String message) {
        if(!ready||dead)return;
        ui.post(()->{if(!dead&&ready)view.postWebMessage(new WebMessage(message),Uri.parse(ORIGIN));});
    }
    public final class Native {
        @JavascriptInterface public void send(String json) {
            if(dead||json==null||json.length()>1150000)return;
            control.execute(()->{
                try {
                    JSONObject p=new JSONObject(json);String op=p.optString("op");
                    if("ready".equals(op)){ready=true;link.ready();ui.post(()->{alerts.ready();deviceTools.state();});return;}
                    if(deviceTools.locked())return;
                    if("monitorDisplay".equals(op)){
                        ui.post(()->{
                            if(dead)return;
                            boolean owner=resumed&&isInteractive()&&link.monitorOwner(p.optString("_pc"),p.optString("scope"));
                            boolean enable=owner&&p.optBoolean("full"),screen=p.optBoolean("screen");
                            boolean saving=owner&&!screen&&p.optBoolean("saving");
                            link.monitorSaving(saving?p.optString("scope"):"");
                            deviceTools.privateScreen(enable&&screen);
                            deskDisplay(enable,p.optString("rotation"),!saving||p.optBoolean("keepAwake"));
                            if(enable)watchBattery(p.optString("scope"));
                        });
                        return;
                    }
                    if(("monitorRead".equals(op)||"audioSet".equals(op)||"monitorShot".equals(op))&&!resumed)return;
                    if("storage".equals(op)){
                        String task=p.optString("action");
                        if("status".equals(task)||"clean".equals(task))ui.post(()->storage.request(task));
                        return;
                    }
                    if("update".equals(op)){
                        ui.post(()->{if(isInteractive())updates.request(p.optString("action"),p.optBoolean("value"));});return;
                    }
                    if("deviceTools".equals(op)){ui.post(()->deviceTools.handle(p));return;}
                    if("background".equals(op)){ui.post(()->alerts.background(p.optBoolean("value")));return;}
                    if("replyAlerts".equals(op)){ui.post(()->alerts.settings(p.optBoolean("value")));return;}
                    if("alertPermission".equals(op)){ui.post(()->alerts.openPermission());return;}
                    if("voice".equals(op)){ui.post(()->askVoice(p.optString("rid")));return;}
                    if("notices".equals(op)){
                        try(BufferedReader reader=new BufferedReader(new InputStreamReader(getAssets().open("notices.txt"),java.nio.charset.StandardCharsets.UTF_8))){
                            StringBuilder text=new StringBuilder();
                            String line;while((line=reader.readLine())!=null)text.append(line).append('\n');
                            ui.post(()->{if(!dead)new android.app.AlertDialog.Builder(MainActivity.this)
                                .setTitle("Giấy phép thành phần").setMessage(text.toString()).setPositiveButton("Đóng",null).show();});
                        }return;
                    }
                    if("selectImage".equals(op)){
                        ui.post(()->{
                            if(dead||!imageRequest.isEmpty())return;
                            imageRequest=p.optString("rid");
                            try{startActivityForResult(Photo.chooser(),89);}
                            catch(RuntimeException e){
                                emit(Link.obj("kind","photo","rid",imageRequest,"error","Không mở được trình chọn ảnh.").toString());imageRequest="";
                            }
                        });return;
                    }
                    if("castAccept".equals(op)){ui.post(()->askProjection(p));return;}
                    if("castDecline".equals(op)){link.castEnded(p.optString("session"),"Điện thoại đã từ chối chia sẻ.");return;}
                    if("castStop".equals(op)){CastService.stop("");return;}
                    if("touchSettings".equals(op)){ui.post(()->deviceTools.handle(Link.obj("action","touch")));return;}
                    if("back".equals(op)){ui.post(()->moveTaskToBack(true));return;}
                    if("copy".equals(op)){
                        ui.post(()->{
                            ((ClipboardManager)getSystemService(CLIPBOARD_SERVICE)).setPrimaryClip(ClipData.newPlainText("Umi Link",p.optString("text")));
                            if(Build.VERSION.SDK_INT<33) emit(Link.obj("kind","toast","message","Đã sao chép.").toString());
                        });return;
                    }
                    link.action(p);
                } catch(Exception ignored) {}
            });
        }
    }
    // Battery information stays in this Activity. The PC cannot supply a
    // phoneBattery packet or receive a copy of the Android battery status.
    private String batteryScope="";
    private final BroadcastReceiver batteryReceiver=new BroadcastReceiver(){
        @Override public void onReceive(Context context,Intent intent){
            if(!Intent.ACTION_BATTERY_CHANGED.equals(intent.getAction())||batteryScope.isEmpty()||
                    !deskFull||!resumed||!isInteractive())return;
            int level=intent.getIntExtra(BatteryManager.EXTRA_LEVEL,-1);
            int scale=intent.getIntExtra(BatteryManager.EXTRA_SCALE,-1);
            int state=intent.getIntExtra(BatteryManager.EXTRA_STATUS,-1);
            boolean charging=state==BatteryManager.BATTERY_STATUS_CHARGING||
                    state==BatteryManager.BATTERY_STATUS_FULL&&intent.getIntExtra(BatteryManager.EXTRA_PLUGGED,0)!=0;
            int percent=scale>0&&level>=0&&level<=scale?Math.round(100f*level/scale):-1;
            emit(Link.obj("kind","phoneBattery","scope",batteryScope,"level",percent,"charging",charging).toString());
        }
    };
    private void publishBattery(String scope){
        if(scope.isEmpty()||!scope.equals(batteryScope)||!deskFull||!resumed||!isInteractive())return;
        try{
            BatteryManager battery=getSystemService(BatteryManager.class);
            int percent=battery.getIntProperty(BatteryManager.BATTERY_PROPERTY_CAPACITY);
            if(percent>=0&&percent<=100)emit(Link.obj("kind","phoneBattery","scope",scope,"level",percent,
                "charging",battery.isCharging()).toString());
        }catch(RuntimeException ignored){}
    }
    private void watchBattery(String scope){
        if(scope.isEmpty())return;
        if(scope.equals(batteryScope)){publishBattery(scope);return;}
        stopBattery();
        batteryScope=scope;
        try{
            IntentFilter filter=new IntentFilter(Intent.ACTION_BATTERY_CHANGED);
            Intent initial=Build.VERSION.SDK_INT>=33?registerReceiver(batteryReceiver,filter,Context.RECEIVER_NOT_EXPORTED):
                registerReceiver(batteryReceiver,filter);
            if(initial!=null)batteryReceiver.onReceive(this,initial);
        }catch(RuntimeException ignored){}
        // The first sticky event may be lost while WebView changes orientation.
        // Refresh once after layout, without polling or waking a hidden activity.
        publishBattery(scope);
        ui.postDelayed(()->publishBattery(scope),650);
    }
    private void stopBattery(){
        if(batteryScope.isEmpty())return;
        batteryScope="";
        try{unregisterReceiver(batteryReceiver);}catch(IllegalArgumentException ignored){}
    }
    // This only changes the current Activity. No overlay, projection,
    // accessibility or wake-lock permission is needed to display telemetry.
    @SuppressWarnings("deprecation")
    private void deskDisplay(boolean full,String rotation,boolean keepAwake){
        if(!full)stopBattery();
        Window window=getWindow();
        View decor=window.getDecorView();
        if(full&&keepAwake)window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        else if(deskFull||full)window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        if(full&&!deskFull){
            savedDecor=decor.getSystemUiVisibility();
            if(Build.VERSION.SDK_INT>=30){
                WindowInsetsController bars=window.getInsetsController();
                if(bars!=null){
                    savedBars=bars.getSystemBarsBehavior();
                    bars.setSystemBarsBehavior(WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
                    bars.hide(WindowInsets.Type.systemBars());
                }
            }else decor.setSystemUiVisibility(savedDecor|View.SYSTEM_UI_FLAG_FULLSCREEN|
                View.SYSTEM_UI_FLAG_HIDE_NAVIGATION|View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY);
        }else if(!full&&deskFull){
            if(Build.VERSION.SDK_INT>=30){
                WindowInsetsController bars=window.getInsetsController();
                if(bars!=null){bars.setSystemBarsBehavior(savedBars);bars.show(WindowInsets.Type.systemBars());}
            }else decor.setSystemUiVisibility(savedDecor);
        }else if(!full)return;
        deskFull=full;
        int orientation=!full||"portrait".equals(rotation)?android.content.pm.ActivityInfo.SCREEN_ORIENTATION_PORTRAIT:
            "landscape".equals(rotation)?android.content.pm.ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE:
            android.content.pm.ActivityInfo.SCREEN_ORIENTATION_FULL_SENSOR;
        try{if(getRequestedOrientation()!=orientation)setRequestedOrientation(orientation);}
        catch(IllegalStateException ignored){} // Multi-window can constrain rotation.
        decor.requestApplyInsets();
    }
    @Override public void onBackPressed(){
        if(deviceTools!=null&&deviceTools.locked()){moveTaskToBack(true);return;}
        if(ready)emit("{\"kind\":\"back\"}");else super.onBackPressed();
    }
    boolean isInteractive(){return visible&&!dead&&deviceTools!=null&&!deviceTools.locked();}
    void lockChanged(){
        if(deviceTools==null||dead)return;
        boolean interactive=visible&&!deviceTools.locked();
        if(!interactive&&terminal!=null)terminal.cancel();
        if(!interactive){deskDisplay(false,"",false);if(link!=null){link.monitorSaving("");link.stopScreen();}}
        if(link!=null)link.monitorForeground=interactive&&resumed;
        if(ready)emit(Link.obj("kind","monitorVisibility","visible",interactive&&resumed).toString());
        if(link!=null)link.visible(interactive);
        if(alerts!=null)alerts.visible(interactive);
        if(interactive&&ready&&link!=null){link.ready();if(updates!=null)updates.request("watch",false);}
    }
    @Override public void onResume(){
        super.onResume();visible=true;resumed=true;ui.removeCallbacks(pause);if(view!=null)view.onResume();
        if(storage!=null)storage.resume();
        if(link!=null)link.foreground(true);
        lockChanged();
        if(deviceTools!=null)deviceTools.resumed();
    }
    @Override public void onPause(){
        resumed=false;if(link!=null){link.monitorForeground=false;link.stopScreen();}
        if(link!=null)link.monitorSaving("");
        deskDisplay(false,"",false);
        if(ready)emit(Link.obj("kind","monitorVisibility","visible",false).toString());
        if(view!=null)view.onPause();super.onPause();
    }
    @Override public void onStop(){
        if(terminal!=null)terminal.cancel();
        visible=false;if(deviceTools!=null)deviceTools.hidden();if(link!=null)link.visible(false);if(alerts!=null)alerts.visible(false);
        super.onStop();ui.postDelayed(pause,20000);
    }
    @Override public void onDestroy(){
        dead=true;stopBattery();ui.removeCallbacksAndMessages(null);control.shutdownNow();photos.shutdownNow();
        if(storage!=null)storage.close();
        if(updates!=null)updates.close();
        if(deviceTools!=null)deviceTools.destroy();
        if(powerAuth!=null)powerAuth.cancel();
        if(terminal!=null)terminal.cancel();
        if(alerts!=null)alerts.destroy();CastService.stop("");if(link!=null)link.close();if(view!=null){view.removeJavascriptInterface("UmiAndroid");view.destroy();}
        super.onDestroy();
    }
}
