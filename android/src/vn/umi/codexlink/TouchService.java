package vn.umi.codexlink;

import android.accessibilityservice.AccessibilityService;
import android.accessibilityservice.GestureDescription;
import android.app.KeyguardManager;
import android.graphics.Path;
import android.graphics.Point;
import android.os.*;
import android.view.WindowManager;
import android.view.accessibility.AccessibilityEvent;
import org.json.JSONObject;

/** Gesture output only. Does not inspect app nodes or request accessibility event content. */
public final class TouchService extends AccessibilityService {
    private static volatile TouchService instance;
    static boolean available(){return instance!=null;}
    @Override protected void onServiceConnected(){
        super.onServiceConnected();instance=this;
        android.accessibilityservice.AccessibilityServiceInfo info=getServiceInfo();
        if(info!=null){info.eventTypes=0;setServiceInfo(info);}
    }
    @Override public void onAccessibilityEvent(AccessibilityEvent event){}
    @Override public void onInterrupt(){}
    @Override public void onDestroy(){if(instance==this)instance=null;super.onDestroy();}
    static void run(JSONObject p){
        TouchService service=instance;
        if(service==null||!CastService.canControl(p.optString("session")))return;
        new Handler(Looper.getMainLooper()).post(()->service.dispatch(p));
    }
    private void dispatch(JSONObject p){
        if(!CastService.canControl(p.optString("session")))return;
        KeyguardManager keyguard=getSystemService(KeyguardManager.class);
        if(keyguard==null||keyguard.isKeyguardLocked())return;
        String action=p.optString("action");
        switch(action){
            case "back":performGlobalAction(GLOBAL_ACTION_BACK);return;
            case "home":performGlobalAction(GLOBAL_ACTION_HOME);return;
            case "recent":performGlobalAction(GLOBAL_ACTION_RECENTS);return;
            case "tap":case "swipe":case "hold":break;
            default:return;
        }
        Point size=new Point();
        ((WindowManager)getSystemService(WINDOW_SERVICE)).getDefaultDisplay().getRealSize(size);
        double x=p.optDouble("x",-1),y=p.optDouble("y",-1),ex=p.optDouble("endX",x),ey=p.optDouble("endY",y);
        if(x<0||y<0||x>1||y>1||ex<0||ey<0||ex>1||ey>1||!Double.isFinite(x+y+ex+ey))return;
        Path path=new Path();path.moveTo((float)x*(size.x-1),(float)y*(size.y-1));
        if(action.equals("swipe"))path.lineTo((float)ex*(size.x-1),(float)ey*(size.y-1));
        long duration=action.equals("tap")?42:action.equals("hold")?630:Math.max(90,Math.min(850,p.optInt("duration",210)));
        try{
            GestureDescription gesture=new GestureDescription.Builder().addStroke(
                new GestureDescription.StrokeDescription(path,0,duration)).build();
            dispatchGesture(gesture,null,null);
        }catch(RuntimeException ignored){}
    }
}
