package vn.umi.codexlink;

import android.app.AlertDialog;
import android.content.*;
import android.graphics.Typeface;
import android.os.*;
import android.view.*;
import android.widget.*;
import org.json.JSONObject;

// Only a person at the receiving phone can grant this one-shot request.
// No WebView operation can send a consent decision or replace the command.
final class PhoneTerminal {
    private final MainActivity owner;
    private final Link link;
    private final Handler main=new Handler(Looper.getMainLooper());
    private Link.Session peer;
    private String ticket="",rid="",command="";
    private AlertDialog prompt;
    private ServiceConnection bound;
    private final Runnable expired=()->finish(null,"Điện thoại không xác nhận kịp hoặc lệnh đã hết giờ.");
    PhoneTerminal(MainActivity activity,Link connection){owner=activity;link=connection;}
    private boolean valid(){return owner.isInteractive()&&link.same(peer)&&peer.terminal;}
    void receive(Link.Session session,JSONObject msg){
        if("terminalCancel".equals(msg.optString("kind"))){
            if(peer==session&&ticket.equals(msg.optString("ticket")))clear();
            return;
        }
        String text=msg.optString("command"),key=msg.optString("ticket"),id=msg.optString("rid");
        if(!link.same(session)||!session.terminal||!key.matches("[a-f0-9]{24}")||!id.matches("[a-fA-F0-9-]{36}")||!TerminalService.valid(text))return;
        if(peer!=null||!owner.isInteractive()||!owner.hasWindowFocus()||CastService.active()){
            link.terminalReply(session,Link.obj("op","terminalResult","ticket",key,"rid",id,"message","Hãy mở và mở khóa Umi Link trên điện thoại, tắt chiếu màn hình rồi thử lại."));
            return;
        }
        peer=session;ticket=key;rid=id;command=text;
        try{
            int pad=(int)(20*owner.getResources().getDisplayMetrics().density);
            LinearLayout layout=new LinearLayout(owner);layout.setOrientation(LinearLayout.VERTICAL);
            layout.setPadding(pad,pad/2,pad,0);
            TextView note=new TextView(owner);
            note.setText(link.hostName()+" muốn chạy một lệnh trên điện thoại. Kết quả sẽ gửi về PC này.");
            TextView body=new TextView(owner);body.setText(command);body.setTypeface(Typeface.MONOSPACE);
            body.setTextDirection(View.TEXT_DIRECTION_LTR);body.setTextSize(15);body.setPadding(0,pad,0,pad);
            layout.addView(note);layout.addView(body);
            ScrollView scroll=new ScrollView(owner);scroll.addView(layout);
            prompt=new AlertDialog.Builder(owner).setTitle("Cho phép chạy lệnh Android?").setView(scroll)
                .setNegativeButton("Từ chối",(d,w)->finish(null,"Điện thoại đã từ chối."))
                .setPositiveButton("Chạy một lần",(d,w)->approve(key))
                .setOnCancelListener(d->finish(null,"Điện thoại đã từ chối.")).create();
            prompt.getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);
            prompt.show();
            Button yes=prompt.getButton(AlertDialog.BUTTON_POSITIVE);
            yes.setFilterTouchesWhenObscured(true);yes.setEnabled(false);
            // A long command cannot hide its last arguments below the fold.
            main.postDelayed(()->{
                if(!key.equals(ticket)||prompt==null)return;
                if(!scroll.canScrollVertically(1)){yes.setEnabled(true);return;}
                yes.setText("Cuộn xem hết lệnh");
                scroll.setOnScrollChangeListener((v,x,y,ox,oy)->{
                    if(!v.canScrollVertically(1)&&key.equals(ticket)&&prompt!=null){
                        yes.setText("Chạy một lần");yes.setEnabled(true);
                    }
                });
            },900);
            main.postDelayed(expired,45000);
        }catch(RuntimeException e){finish(null,"Không mở được xác nhận trên điện thoại.");}
    }
    private void approve(final String key){
        if(!key.equals(ticket)||bound!=null||!valid()||CastService.active()){finish(null,"Không còn quyền chạy lệnh.");return;}
        prompt=null;main.removeCallbacks(expired);main.postDelayed(expired,34000);
        ServiceConnection service=new ServiceConnection(){
            @Override public void onServiceConnected(ComponentName name,IBinder binder){
                if(bound!=this||!ticket.equals(key)||!valid())return;
                Message request=Message.obtain(null,1);
                Bundle data=new Bundle();data.putString("command",command);request.setData(data);
                request.replyTo=new Messenger(new Handler(Looper.getMainLooper(),reply->{
                    if(bound==this&&ticket.equals(key)&&reply.what==2)finish(reply.getData(),"");
                    return true;
                }));
                try{new Messenger(binder).send(request);}catch(RemoteException e){finish(null,"Không khởi động được lệnh.");}
            }
            @Override public void onServiceDisconnected(ComponentName name){if(bound==this)finish(null,"Tiến trình chạy lệnh đã đóng.");}
        };
        try{
            bound=service;
            if(!owner.bindService(new Intent(owner,TerminalService.class),service,Context.BIND_AUTO_CREATE))finish(null,"Không mở được phiên Android cách ly.");
        }catch(RuntimeException e){finish(null,"Không mở được phiên Android cách ly.");}
    }
    private void finish(Bundle b,String error){
        if(peer!=null&&link.same(peer)&&peer.terminal){
            JSONObject answer=Link.obj("op","terminalResult","rid",rid,"ticket",ticket,
                "message",b==null?error:b.getString("message",""),"output",b==null?"":b.getString("output",""),
                "cut",b!=null&&b.getBoolean("cut",false),"exitCode",b!=null&&b.containsKey("exitCode")?b.getInt("exitCode"):JSONObject.NULL);
            link.terminalReply(peer,answer);
        }
        clear();
    }
    void cancel(){if(peer!=null)finish(null,"Điện thoại đã đóng yêu cầu.");}
    void check(){if(peer!=null&&!valid())clear();}
    private void clear(){
        main.removeCallbacksAndMessages(null);
        peer=null;ticket="";rid="";command="";
        if(prompt!=null){prompt.dismiss();prompt=null;}
        if(bound!=null){try{owner.unbindService(bound);}catch(RuntimeException ignored){}bound=null;}
    }
}
