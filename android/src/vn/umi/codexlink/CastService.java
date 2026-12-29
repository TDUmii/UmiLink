package vn.umi.codexlink;

import android.app.*;
import android.content.*;
import android.content.pm.ServiceInfo;
import android.graphics.Point;
import android.hardware.display.*;
import android.media.*;
import android.media.projection.*;
import android.os.*;
import android.util.DisplayMetrics;
import android.view.*;
import java.io.*;
import java.nio.*;
import java.util.concurrent.atomic.*;
import org.json.JSONObject;

/** Foreground, consent-bound Android display capture. One consent, one PC, one session. */
public final class CastService extends Service {
    static final String CHANNEL="umi-screen-share";
    static final String STOP="vn.umi.codexlink.STOP";
    static final int NOTIFICATION=501;
    private static volatile CastService running;
    private static volatile Link pending;
    private final AtomicBoolean ending=new AtomicBoolean();
    private HandlerThread thread;
    private Handler handler;
    private MediaProjection projection;
    private VirtualDisplay virtual;
    private MediaCodec codec;
    private Surface surface;
    private volatile Link link;
    private volatile String session="";
    private volatile boolean canAct;
    private int width,height,dpi,sourceW,sourceH,frameNo;
    private int longEdge=1440,bitrate=5500000,rate=40;
    private byte[] config;
    private BroadcastReceiver locked;
    private DisplayManager.DisplayListener rotation;
    static void prepare(Link transport){pending=transport;}
    static boolean active(){return running!=null&&!running.ending.get();}
    static boolean canControl(String token){CastService c=running;return c!=null&&!c.ending.get()&&!token.isEmpty()&&c.session.equals(token)&&c.canAct&&c.link!=null&&c.link.castActive(token);}
    static void stop(String token){CastService s=running;if(s!=null&&(token.isEmpty()||s.session.equals(token)))s.finish("Đã dừng chiếu điện thoại.");}
    static void keyFrame(String token){
        CastService s=running;if(s!=null&&s.session.equals(token)&&s.handler!=null)s.handler.post(()->{
            try{if(s.codec!=null){Bundle b=new Bundle();b.putInt(MediaCodec.PARAMETER_KEY_REQUEST_SYNC_FRAME,0);s.codec.setParameters(b);}}catch(Exception ignored){}
        });
    }
    @Override public IBinder onBind(Intent intent){return null;}
    @Override public int onStartCommand(Intent intent,int flags,int id){
        if(intent==null||STOP.equals(intent.getAction())){finish("Đã dừng chiếu điện thoại.");return START_NOT_STICKY;}
        if(running!=null)return START_NOT_STICKY;
        link=pending;pending=null;
        session=intent.getStringExtra("session");
        Intent grant=intent.getParcelableExtra("grant");
        if(link==null||session==null||grant==null||!link.castActive(session)){stopSelf();return START_NOT_STICKY;}
        canAct=intent.getBooleanExtra("control",false)&&TouchService.available();
        String profile=intent.getStringExtra("profile");
        if("eco".equals(profile)){longEdge=960;bitrate=2200000;rate=25;}
        if("sharp".equals(profile)){longEdge=1920;bitrate=9500000;rate=50;}
        running=this;
        try {
            NotificationManager nm=getSystemService(NotificationManager.class);
            NotificationChannel channel=new NotificationChannel(CHANNEL,"Chia sẻ màn hình với PC",NotificationManager.IMPORTANCE_LOW);
            channel.setShowBadge(false);nm.createNotificationChannel(channel);
            PendingIntent stop=PendingIntent.getService(this,1,new Intent(this,CastService.class).setAction(STOP),PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT);
            PendingIntent open=PendingIntent.getActivity(this,2,new Intent(this,MainActivity.class),PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT);
            Notification n=new Notification.Builder(this,CHANNEL).setSmallIcon(android.R.drawable.ic_menu_view)
                .setContentTitle(canAct?"PC đang xem và điều khiển":"Đang chia sẻ màn hình với PC")
                .setContentText("Umi Link · "+link.hostName()).setContentIntent(open).setOngoing(true)
                .addAction(new Notification.Action.Builder(null,"Dừng chiếu",stop).build()).build();
            if(Build.VERSION.SDK_INT>=29)startForeground(NOTIFICATION,n,ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION);
            else startForeground(NOTIFICATION,n);
            thread=new HandlerThread("UmiScreenEncode",android.os.Process.THREAD_PRIORITY_DISPLAY);thread.start();handler=new Handler(thread.getLooper());
            projection=getSystemService(MediaProjectionManager.class).getMediaProjection(Activity.RESULT_OK,grant);
            if(projection==null)throw new IllegalStateException();
            projection.registerCallback(new MediaProjection.Callback(){
                @Override public void onStop(){finish("Android đã kết thúc chia sẻ.");}
                @Override public void onCapturedContentResize(int w,int h){if(Build.VERSION.SDK_INT>=34)resize(w,h);}
            },handler);
            locked=new BroadcastReceiver(){@Override public void onReceive(Context c,Intent i){finish("Đã dừng chiếu khi khóa màn hình.");}};
            if(Build.VERSION.SDK_INT>=33)registerReceiver(locked,new IntentFilter(Intent.ACTION_SCREEN_OFF),Context.RECEIVER_NOT_EXPORTED);
            else registerReceiver(locked,new IntentFilter(Intent.ACTION_SCREEN_OFF));
            rotation=new DisplayManager.DisplayListener(){
                public void onDisplayAdded(int id){}public void onDisplayRemoved(int id){}
                public void onDisplayChanged(int id){if(id==Display.DEFAULT_DISPLAY&&Build.VERSION.SDK_INT<34)resizeDisplay();}
            };
            getSystemService(DisplayManager.class).registerDisplayListener(rotation,handler);
            handler.post(this::resizeDisplay);
        }catch(Exception e){finish("Android chưa cấp quyền chiếu. Mở lại Umi Link và thử lại.");}
        return START_NOT_STICKY;
    }
    private void resizeDisplay(){
        DisplayMetrics metrics=new DisplayMetrics();
        ((WindowManager)getSystemService(WINDOW_SERVICE)).getDefaultDisplay().getRealMetrics(metrics);
        dpi=metrics.densityDpi;resize(metrics.widthPixels,metrics.heightPixels);
    }
    private void resize(int w,int h){
        if(ending.get()||w<1||h<1||w==sourceW&&h==sourceH)return;
        sourceW=w;sourceH=h;
        float factor=Math.min(1,longEdge/(float)Math.max(w,h));
        width=Math.max(64,Math.round(w*factor/8f)*8);height=Math.max(64,Math.round(h*factor/8f)*8);
        try{
            if(virtual!=null)virtual.setSurface(null);
            releaseCodec();config=null;
            MediaFormat fmt=MediaFormat.createVideoFormat(MediaFormat.MIMETYPE_VIDEO_AVC,width,height);
            fmt.setInteger(MediaFormat.KEY_COLOR_FORMAT,MediaCodecInfo.CodecCapabilities.COLOR_FormatSurface);
            fmt.setInteger(MediaFormat.KEY_BIT_RATE,bitrate);fmt.setInteger(MediaFormat.KEY_FRAME_RATE,rate);
            fmt.setInteger(MediaFormat.KEY_I_FRAME_INTERVAL,2);fmt.setFloat(MediaFormat.KEY_MAX_FPS_TO_ENCODER,rate);
            if(Build.VERSION.SDK_INT>=29)fmt.setInteger(MediaFormat.KEY_MAX_B_FRAMES,0);
            fmt.setLong(MediaFormat.KEY_REPEAT_PREVIOUS_FRAME_AFTER,1500000);
            codec=MediaCodec.createEncoderByType(MediaFormat.MIMETYPE_VIDEO_AVC);
            codec.setCallback(new MediaCodec.Callback(){
                public void onInputBufferAvailable(MediaCodec c,int i){}
                public void onError(MediaCodec c,MediaCodec.CodecException e){if(c==codec)finish("Bộ mã hóa Android đã dừng.");}
                public void onOutputFormatChanged(MediaCodec c,MediaFormat f){
                    if(c!=codec)return;
                    ByteArrayOutputStream buf=new ByteArrayOutputStream();
                    for(String key:new String[]{"csd-0","csd-1"})if(f.containsKey(key)){
                        ByteBuffer b=f.getByteBuffer(key).duplicate();byte[] part=new byte[b.remaining()];b.get(part);buf.write(part,0,part.length);
                    }
                    if(buf.size()>0)config=buf.toByteArray();
                }
                public void onOutputBufferAvailable(MediaCodec c,int index,MediaCodec.BufferInfo info){
                    try{
                        if(ending.get()||c!=codec||info.size<1)return;
                        ByteBuffer src=c.getOutputBuffer(index);if(src==null)return;
                        src.position(info.offset);src.limit(info.offset+info.size);
                        if((info.flags&MediaCodec.BUFFER_FLAG_CODEC_CONFIG)!=0){config=new byte[info.size];src.get(config);return;}
                        boolean key=(info.flags&MediaCodec.BUFFER_FLAG_KEY_FRAME)!=0;
                        int header=key&&config!=null?config.length:0;
                        if(info.size+header>2000000){finish("Hình quá lớn. Chọn chế độ Tiết kiệm rồi thử lại.");return;}
                        ByteBuffer packet=ByteBuffer.allocate(20+header+info.size).order(ByteOrder.BIG_ENDIAN);
                        packet.put((byte)0x55).put((byte)0x41).put((byte)1).put((byte)(key?1:0));
                        packet.putInt(++frameNo).putShort((short)width).putShort((short)height).putLong(info.presentationTimeUs);
                        if(header>0)packet.put(config);packet.put(src);
                        if(!link.sendCast(session,packet.array(),key))finish("Đường truyền đã ngắt. Chia sẻ màn hình đã dừng.");
                    }catch(Exception e){finish("Không gửi được khung hình Android.");}
                    finally{try{c.releaseOutputBuffer(index,false);}catch(Exception ignored){}}
                }
            },handler);
            codec.configure(fmt,null,null,MediaCodec.CONFIGURE_FLAG_ENCODE);
            surface=codec.createInputSurface();codec.start();
            if(virtual==null){
                virtual=projection.createVirtualDisplay("Umi Link",width,height,dpi>0?dpi:320,DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR,surface,null,handler);
                if(virtual==null)throw new IOException();
            }else{virtual.resize(width,height,dpi>0?dpi:320);virtual.setSurface(surface);}
            link.castStarted(session,canAct,width,height);
        }catch(Exception e){finish("Điện thoại không hỗ trợ cấu hình này. Chọn Tiết kiệm rồi thử lại.");}
    }
    private void releaseCodec(){
        MediaCodec old=codec;codec=null;
        if(old!=null){try{old.stop();}catch(Exception ignored){}try{old.release();}catch(Exception ignored){}}
        if(surface!=null){surface.release();surface=null;}
    }
    private void finish(String reason){
        if(!ending.compareAndSet(false,true))return;
        canAct=false;
        if(link!=null)link.castEnded(session,reason);
        stopSelf();
    }
    @Override public void onDestroy(){
        ending.set(true);canAct=false;
        if(running==this)running=null;
        if(locked!=null)try{unregisterReceiver(locked);}catch(Exception ignored){}
        if(rotation!=null)getSystemService(DisplayManager.class).unregisterDisplayListener(rotation);
        if(handler!=null)handler.post(()->{
            if(virtual!=null)virtual.release();releaseCodec();
            if(projection!=null)try{projection.stop();}catch(Exception ignored){}
            thread.quitSafely();
        });
        if(link!=null)link.castEnded(session,"Đã dừng chiếu.");
        stopForeground(STOP_FOREGROUND_REMOVE);super.onDestroy();
    }
}
