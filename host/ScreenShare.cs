using System.Drawing;
using System.Net;
using System.Security.Cryptography;

namespace UmiLink;

// A screen lease belongs to one authenticated wire. Only the local Windows
// shell can show (or dismiss) its indicator. No frame is stored in history.
internal sealed partial class LinkServer
{
    internal sealed record ScreenNotice(string Name,bool Control,int Index,Action Stop);
    internal Func<ScreenNotice,Task<IDisposable?>>? ShowScreenNotice;
    internal IScreenSurface Surface {get;init;}=new WindowsSurface();
    internal Func<long> ScreenClock {get;init;}=()=>Environment.TickCount64;
    private sealed class Lease(Wire wire,string rid,bool control,int index,ScreenArea area,long now)
    {
        internal readonly Wire Wire=wire;
        internal readonly string Rid=rid,Id=Json.Id(),Revision=wire.AccessRevision;
        internal readonly bool Control=control;
        internal readonly int Index=index;
        internal readonly ScreenArea Area=area;
        internal readonly long Started=now;
        internal long Ping=now,LastFrame=now-1000,LastInput=now-1000,Frame,Input;
        internal readonly Queue<(string Key,long At)> Tokens=new();
        internal bool Pulling;
        internal byte[]? Digest;
        internal IDisposable? Notice;
    }
    private Lease? screen;
    internal bool SharingScreen {get{lock(guard)return screen!=null;}}
    internal static bool LocalRoute(string via,IPAddress local,IPAddress other,Adapter[] networks)
        =>via=="usb"&&IPAddress.IsLoopback(local)&&IPAddress.IsLoopback(other)||
          via=="wifi"&&networks.Any(a=>a.Ip.Equals(local)&&InviteTarget.OnLan(other,a));
    private bool ScreenLocal(Wire w)=>IPAddress.TryParse(w.Address,out var ip)&&LocalRoute(w.Via,w.LocalAddress,ip,adapters);
    private bool ScreenGranted(Wire w)=>w.SupportsScreen&&Allowed(w)&&ScreenLocal(w)&&
        storage.Current.Paired.Any(d=>d.Kid==w.Kid&&d.Screen);
    private bool Live(Lease s)=>screen==s&&s.Revision==s.Wire.AccessRevision&&ScreenGranted(s.Wire)&&
        ScreenClock()-s.Ping<7500&&ScreenClock()-s.Started<15*60_000&&!exit.IsCancellationRequested;
    private void CheckScreenLocked()
    {
        if(screen is {} s&&!Live(s))EndScreenLocked("Phiên đã hết hạn hoặc quyền trên PC đã thay đổi.");
    }
    private void EndScreenLocked(string message)
    {
        if(screen is not {} s)return;
        screen=null;s.Notice?.Dispose();s.Notice=null;s.Tokens.Clear();
        if(s.Wire.Open)s.Wire.Send(new{kind="screenEnded",scope=s.Wire.Monitor.Scope,rid=s.Rid,message});
    }
    internal void StopScreen(){lock(guard)EndScreenLocked("Đã dừng từ PC.");}
    private void ScreenMessage(Wire w,JsonElement p)
    {
        string op=p.Str("op"),rid=p.Str("rid",48);
        if(!Guid.TryParseExact(rid,"D",out _)||p.Str("scope")!=w.Monitor.Scope)return;
        void Fail(string message)=>w.Send(new{kind="screenEnded",scope=w.Monitor.Scope,rid,message});
        lock(guard){
            CheckScreenLocked();
            if(op=="screenStart"){
                if(!ScreenGranted(w)){Fail("Cần quyền Màn hình PC và kết nối Wi-Fi nội bộ hoặc USB.");return;}
                if(screen!=null){Fail("PC đang chia sẻ màn hình. Hãy dừng phiên hiện tại trước.");return;}
                if(!Surface.Interactive||ShowScreenNotice==null){Fail("Mở khóa PC rồi thử lại.");return;}
                var areas=Surface.Areas();
                long index=p.Num("index");
                if(index<0||index>=areas.Length){Fail("Màn hình đã thay đổi. Hãy mở lại.");return;}
                var fresh=screen=new Lease(w,rid,p.Is("control"),(int)index,areas[index],ScreenClock());
                _=Task.Run(()=>StartScreen(fresh,areas.Length));
                return;
            }
            if(screen is not {} s||s.Wire!=w||s.Rid!=rid)return;
            if(op=="screenStop"){EndScreenLocked("Đã dừng chia sẻ.");return;}
            if(s.Notice==null||p.Str("lease")!=s.Id)return;
            if(op=="screenPull"){
                if(s.Pulling||p.Num("after")!=s.Frame)return;
                s.Pulling=true;s.Ping=ScreenClock();
                bool detail=p.Is("detail");
                _=Task.Run(()=>PullScreen(s,detail));
            }else if(op=="screenInput"){
                ScreenInputLocked(s,p);
            }
        }
    }
    private async Task StartScreen(Lease s,int count)
    {
        try{
            void Stop(){lock(guard)if(screen==s)EndScreenLocked("Đã dừng từ PC.");}
            lock(guard){CheckScreenLocked();if(screen!=s)return;}
            var notice=await ShowScreenNotice!(new(s.Wire.Name,s.Control,s.Index,Stop));
            lock(guard){
                if(!Live(s)||notice==null||!Surface.Interactive){
                    notice?.Dispose();
                    if(screen==s)EndScreenLocked("Không thể hiển thị trạng thái chia sẻ trên PC.");
                    return;
                }
                s.Notice=notice;
                s.Wire.Send(new{kind="screenReady",scope=s.Wire.Monitor.Scope,rid=s.Rid,lease=s.Id,count,index=s.Index,
                    control=s.Control,width=s.Area.Bounds.Width,height=s.Area.Bounds.Height});
            }
            while(true){
                await Task.Delay(750,exit.Token);
                lock(guard){
                    if(screen!=s)return;
                    CheckScreenLocked();
                    if(screen==s&&!Surface.Interactive)EndScreenLocked("PC đã khóa hoặc chuyển màn hình bảo mật.");
                }
            }
        }catch{
            lock(guard)if(screen==s)EndScreenLocked("Không thể tiếp tục chia sẻ trên PC.");
        }
    }
    private bool SameDisplay(Lease s)=>Surface.Interactive&&Surface.Areas().ElementAtOrDefault(s.Index)==s.Area;
    private async Task PullScreen(Lease s,bool detail)
    {
        try{
            // One in flight. The phone acknowledges a decoded frame before the
            // next pull. Fast senders cannot build an unbounded encode queue.
            var wait=(detail?380:220)-(ScreenClock()-s.LastFrame);
            if(wait>0)await Task.Delay((int)wait,exit.Token);
            long captured;
            lock(guard){
                if(!Live(s))return;
                if(!SameDisplay(s)){EndScreenLocked("Màn hình PC đã thay đổi hoặc đang khóa.");return;}
                captured=ScreenClock();
            }
            var frame=Surface.Capture(s.Area,detail);
            var digest=SHA256.HashData(frame.Jpeg);
            bool same=s.Digest!=null&&digest.AsSpan().SequenceEqual(s.Digest);
            string token=Json.Id();
            var packet=Json.Bytes(new{kind="screenFrame",scope=s.Wire.Monitor.Scope,rid=s.Rid,lease=s.Id,
                number=s.Frame+1,token,same,width=frame.Width,height=frame.Height,x=frame.X,y=frame.Y,
                jpeg=same?null:frame.Jpeg});
            lock(guard){
                if(!Live(s))return;
                if(!SameDisplay(s)||ScreenClock()-captured>=2500){EndScreenLocked("Khung hình đã quá cũ. Hãy kết nối lại.");return;}
                s.Pulling=false;s.Frame++;s.LastFrame=captured;s.Digest=digest;
                s.Tokens.Enqueue((token,captured));
                while(s.Tokens.Count>12)s.Tokens.Dequeue();
                s.Wire.Enqueue(packet,()=>{lock(guard)return Live(s)&&ScreenClock()-captured<2500&&Surface.Interactive;});
            }
        }catch{
            lock(guard)if(screen==s)EndScreenLocked("Không lấy được hình ảnh. Kiểm tra màn hình và mở khóa PC.");
        }
    }
    private void ScreenInputLocked(Lease s,JsonElement p)
    {
        long seq=p.Num("seq"),now=ScreenClock();
        if(seq<=s.Input)return;
        s.Input=seq;
        string problem="";
        try{
            var token=p.Str("token");
            if(!s.Control)problem="Bạn đang ở chế độ chỉ xem.";
            else if(!s.Tokens.Any(t=>t.Key==token&&now-t.At<2500))problem="Hình chưa cập nhật. Chờ ảnh mới rồi thử lại.";
            else if(now-s.LastInput<35)problem="Thao tác quá nhanh.";
            else if(!SameDisplay(s)){EndScreenLocked("Màn hình PC đã thay đổi hoặc đang khóa.");return;}
            else if(ScreenGesture.Parse(p,s.Area.Bounds) is not {} gesture)problem="Thao tác không hợp lệ.";
            else{
                s.LastInput=now;
                if(!Surface.Apply(gesture))problem="Windows chưa nhận thao tác. Kiểm tra cửa sổ đang mở và các phím đang giữ.";
            }
        }catch{problem="PC không nhận được thao tác này.";}
        s.Wire.Send(new{kind="screenAck",scope=s.Wire.Monitor.Scope,rid=s.Rid,lease=s.Id,seq,message=problem});
    }
}
