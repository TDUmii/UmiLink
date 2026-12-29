using System.Buffers.Binary;
namespace UmiLink;

internal sealed class PhoneCast(Func<Wire,bool> allowed)
{
    private readonly object gate=new();
    private volatile Wire? target;
    private volatile string session="",status="idle",notice="";
    private bool control,requestedInput;
    private int w,h;
    public event Action? Changed;
    public event Action<byte[]>? Frame;
    public bool Active=>target!=null;
    public object View()=>new {state=status,name=target?.Name,via=target?.Via,control,width=w,height=h,message=notice};
    public void Request(Wire peer,JsonElement p)
    {
        lock(gate)
        {
            if(target!=null)throw new InvalidOperationException("Đã có yêu cầu chiếu. Hãy kết thúc trước khi mở phiên mới.");
            if(!allowed(peer))throw new IOException("Điện thoại đã mất kết nối.");
            target=peer;session=Json.Id();requestedInput=p.Is("control");control=false;w=h=0;
            status="waiting";notice="";peer.VideoEnabled=true;
            string quality=p.Str("quality",20) switch{"sharp"=>"sharp","eco"=>"eco",_=>"balance"};
            peer.Send(new {kind="castRequest",session,quality,control=requestedInput});
            _=Timeout(session);
        }
        Changed?.Invoke();
    }
    private async Task Timeout(string token)
    {
        await Task.Delay(TimeSpan.FromSeconds(125));
        lock(gate)if(token==session&&status=="waiting")Stop("Hết thời gian xác nhận trên điện thoại.");
    }
    public void Status(Wire peer,JsonElement p)
    {
        lock(gate)
        {
            if(peer!=target||session!=p.Str("session",40)||!allowed(peer))return;
            if(p.Str("state")=="ended"){Stop(p.Str("message",160));return;}
            if(p.Str("state")!="running")return;
            w=(int)p.Num("width");h=(int)p.Num("height");
            if(w<32||h<32||w>2560||h>2560||w*h>4700000){Stop("Kích thước luồng hình không hợp lệ.");return;}
            control=requestedInput&&p.Is("control");status="running";notice="";
        }
        Changed?.Invoke();
    }
    public void Video(Wire peer,byte[] packet)
    {
        if(target!=peer||status!="running"||!allowed(peer)||packet.Length<25)return;
        if(BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(8))!=w||BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(10))!=h)return;
        Frame?.Invoke(packet);
    }
    public void Command(JsonElement p)
    {
        lock(gate)
        {
            if(target==null||status!="running"||!allowed(target))return;
            var action=p.Str("action",20);
            if(action=="refresh"){target.Send(new {kind="castKey",session});return;}
            if(!control||action is not ("tap" or "swipe" or "hold" or "back" or "home" or "recent"))return;
            static double GetCoord(JsonElement q,string key)=>q.Get(key).ValueKind==JsonValueKind.Number?Math.Clamp(q.Get(key).GetDouble(),0,1):0;
            target.Send(new {kind="castTouch",session,action,x=GetCoord(p,"x"),y=GetCoord(p,"y"),endX=GetCoord(p,"endX"),endY=GetCoord(p,"endY"),
                duration=Math.Clamp(p.Num("duration"),0,900)});
        }
    }
    public void Disconnected(Wire peer)
    {
        lock(gate)if(target==peer)Stop("Điện thoại đã ngắt. Hãy yêu cầu chia sẻ lại sau khi kết nối.");
    }
    public void Stop(string message="")
    {
        lock(gate)
        {
            if(target!=null)
            {
                target.Send(new {kind="castStop",session});
                // Keep reading and discarding any last video frame already in flight on this TLS connection.
                target=null;
            }
            status="idle";control=false;session="";notice=message;
        }
        Changed?.Invoke();
    }
}
