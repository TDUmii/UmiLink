namespace UmiLink;

// The existing booleans remain the effective permissions everywhere. Held
// remembers only grants suspended by their owner. A PC revocation clears both.
internal static class DeviceAccess
{
    internal static readonly string[] Keys=["desktopChat","terminal","power","internet","audio","screenshot","screen"];
    private static int Bit(string key)=>key switch{
        "desktopChat"=>1,"terminal"=>2,"power"=>4,"internet"=>8,"audio"=>16,"screenshot"=>32,"screen"=>64,
        _=>throw new InvalidOperationException("Quyền không hợp lệ.")
    };
    internal static bool Active(Trust d,string key)=>key switch{
        "desktopChat"=>d.DesktopChat,"terminal"=>d.Terminal,"power"=>d.Power,"internet"=>d.Internet,"audio"=>d.Audio,"screenshot"=>d.Screenshot,"screen"=>d.Screen,
        _=>throw new InvalidOperationException("Quyền không hợp lệ.")
    };
    internal static bool Suspended(Trust d,string key)=>!Active(d,key)&&(d.Held&Bit(key))!=0;
    internal static string[] Held(Trust d)=>Keys.Where(key=>Suspended(d,key)).ToArray();
    internal static Trust Set(Trust d,string key,bool enabled,bool hold=false)
    {
        int bit=Bit(key);
        if(hold&&(enabled||!Active(d,key)))throw new InvalidOperationException("Chỉ có thể tạm tắt quyền đang bật.");
        var next=d with{Held=hold?d.Held|bit:d.Held&~bit};
        return key switch{
            "desktopChat"=>next with{DesktopChat=enabled},
            "terminal"=>next with{Terminal=enabled},
            "audio"=>next with{Audio=enabled},
            "screenshot"=>next with{Screenshot=enabled},
            "screen"=>next with{Screen=enabled},
            "power"=>next with{Power=enabled,PowerKey=enabled||hold?d.PowerKey:""},
            _=>next with{Internet=enabled,Provisioned=enabled&&d.Internet&&d.Provisioned,
                InternetKey=enabled?(InternetProof.ValidKey(d.InternetKey)?d.InternetKey:InternetProof.NewKey()):"",
                Rendezvous=enabled?(RouteDirectory.Valid(d.Rendezvous)?d.Rendezvous:RouteDirectory.Create()):""}
        };
    }
    internal static void Check(Trust d,string key,string action,string via,bool confirmed)
    {
        bool active=Active(d,key),held=Suspended(d,key);
        if(action=="pause"&&active){
            if(key=="internet"&&via=="remote"&&!confirmed)
                throw new InvalidOperationException("Tắt Internet sẽ ngắt phiên này. Cần xác nhận trước.");
            return;
        }
        if(key=="internet"&&via=="remote")
            throw new InvalidOperationException("Bật lại Internet qua USB hoặc Wi-Fi.");
        if(key=="screen"&&via is not ("wifi" or "usb"))
            throw new InvalidOperationException("Chỉ bật điều khiển màn hình khi cùng mạng nội bộ hoặc dùng USB.");
        if(action=="resume"&&held||action=="request"&&!active&&!held)return;
        throw new InvalidOperationException("Quyền đã thay đổi. Hãy kiểm tra lại trên điện thoại.");
    }
}

internal sealed partial class LinkServer
{
    private sealed record AccessAsk(string Ticket,Wire Wire,string Key,string Revision,long Expires);
    private AccessAsk? accessAsk;
    private readonly Dictionary<string,long> accessClock=new(StringComparer.Ordinal);
    internal event Action? AccessPrompt;
    internal object? AccessRequest {
        get{
            lock(guard){
                var a=accessAsk;
                return a==null||!Allowed(a.Wire)||a.Expires<=Json.Now?null:
                    new{a.Ticket,a.Key,a.Expires,a.Wire.Name,a.Wire.Via};
            }
        }
    }
    private object? AccessView(Wire w)
    {
        lock(guard){
            var prefs=storage.Current;
            var d=prefs.Paired.FirstOrDefault(x=>x.Kid==w.Kid);
            if(d==null||!Allowed(w))return null;
            var pending=accessAsk?.Wire==w&&accessAsk.Expires>Json.Now?accessAsk:null;
            bool Supported(string key)=>key switch{"screenshot"=>w.SupportsScreenshot,"screen"=>w.SupportsScreen,_=>true};
            return new{revision=w.AccessRevision,enabled=DeviceAccess.Keys.Where(k=>Supported(k)&&DeviceAccess.Active(d,k)).ToArray(),
                held=DeviceAccess.Held(d).Where(Supported).ToArray(),internetOn=prefs.Internet,waiting=pending?.Key??"",expires=pending?.Expires??0};
        }
    }
    private void CancelDeviceAccessLocked(string kid)
    {
        if(accessAsk?.Wire.Kid==kid)accessAsk=null;
    }
    private void WriteDevicePolicyLocked(string kid,string key,bool value,bool hold=false)
    {
        if(!storage.Current.Paired.Any(t=>t.Kid==kid))throw new InvalidOperationException("Điện thoại chưa ghép.");
        storage.Change(p=>p with{Paired=p.Paired.Select(d=>d.Kid==kid?DeviceAccess.Set(d,key,value,hold):d).ToArray()});
        CancelDeviceAccessLocked(kid);
        if(!peers.TryGetValue(kid,out var current))return;
        current.AccessRevision=Json.Id();
        if(value)return;
        if(key=="power"||key=="internet"&&current.Via=="remote")Power.Cancel(current.SessionId);
        if(key=="terminal"||key=="internet"&&current.Via=="remote")Terminal.Cancel(current);
        if(key=="internet"&&current.Via=="remote")current.Dispose();
    }
    private void AfterPolicy(string kid,string key,bool enabled)
    {
        if(!enabled&&key is "internet" or "desktopChat")engine.RevokeScheduled(kid,key=="internet");
        SettingsChanged();
    }
    // One local Windows click. Only the selected, currently attached phone may
    // receive a key. Preserve custom hosts and privacy choices. Require the
    // Windows UI to account for every other grant that would be reactivated.
    internal void SetupInternet(string kid,string[] alsoOnline)
    {
        lock(guard){
            if(!peers.TryGetValue(kid,out var wire)||!Allowed(wire)||wire.Via is not ("usb" or "wifi")||
                !wire.SupportsBoundInternet||!wire.SupportsControls)
                throw new InvalidOperationException("Mở Umi Link trên điện thoại và kết nối qua USB hoặc Wi-Fi trước.");
            storage.Change(p=>{
                var d=p.Paired.SingleOrDefault(t=>t.Kid==kid);
                if(d==null||p.Paused||DeviceAccess.Suspended(d,"internet"))
                    throw new InvalidOperationException("Bật lại quyền Internet đã tạm tắt trên điện thoại.");
                var other=p.Paired.Where(t=>!p.Internet&&t.Kid!=kid&&t.Internet).Select(t=>t.Kid).Order(StringComparer.Ordinal);
                if(!other.SequenceEqual(alsoOnline.Order(StringComparer.Ordinal)))
                    throw new InvalidOperationException("Danh sách thiết bị đã thay đổi. Kiểm tra rồi thử lại.");
                return p with {Internet=true,Paired=p.Paired.Select(t=>t.Kid==kid?DeviceAccess.Set(t,"internet",true):t).ToArray()};
            });
            CancelDeviceAccessLocked(kid);
            wire.AccessRevision=Json.Id();
        }
        SettingsChanged();
    }
    public void DevicePolicy(string kid,string option,bool value)
    {
        lock(guard)WriteDevicePolicyLocked(kid,option,value);
        AfterPolicy(kid,option,value);
    }
    private async Task ExpireAccess(AccessAsk a)
    {
        try{await Task.Delay(90_000,exit.Token);}catch(OperationCanceledException){return;}
        lock(guard){
            if(accessAsk!=a)return;
            accessAsk=null;
            a.Wire.AccessRevision=Json.Id();
        }
        Changed?.Invoke();
        if(Allowed(a.Wire)){
            SendOptions(a.Wire);
            a.Wire.Send(new{kind="accessResult",key=a.Key,status="expired"});
        }
    }
    // Called only from the Windows shell. The ticket never goes to the phone.
    internal void DecideAccess(string ticket,bool accept)
    {
        AccessAsk a;bool ok=false;
        lock(guard){
            if(accessAsk is not {} current||current.Ticket!=ticket)
                throw new InvalidOperationException("Yêu cầu quyền đã hết hạn.");
            a=current;
            if(accept&&Allowed(a.Wire)&&Json.Now<a.Expires&&a.Revision==a.Wire.AccessRevision){
                var d=storage.Current.Paired.Single(t=>t.Kid==a.Wire.Kid);
                DeviceAccess.Check(d,a.Key,"request",a.Wire.Via,false);
                WriteDevicePolicyLocked(a.Wire.Kid,a.Key,true);
                ok=true;
            }
            accessAsk=null;
            a.Wire.AccessRevision=Json.Id();
        }
        if(ok)AfterPolicy(a.Wire.Kid,a.Key,true);
        else{Changed?.Invoke();if(Allowed(a.Wire))SendOptions(a.Wire);}
        if(Allowed(a.Wire))a.Wire.Send(new{kind="accessResult",key=a.Key,status=ok?"granted":"declined"});
    }
    private void AccessMessage(Wire w,JsonElement msg)
    {
        var rid=msg.Str("rid",80);
        var action=msg.Str("action",20);
        var key=msg.Str("key",24);
        AccessAsk? prompt=null;
        try{
            lock(guard){
                if(!Allowed(w)||!w.SupportsControls||!Guid.TryParseExact(rid,"D",out _)||
                    msg.Str("revision",75)!=w.AccessRevision||!DeviceAccess.Keys.Contains(key))
                    throw new InvalidOperationException("Phiên hoặc quyền đã thay đổi. Hãy mở lại bảng quyền.");
                if(msg.TryGetProperty("kid",out _)||msg.TryGetProperty("ticket",out _)||
                    key=="screen"&&(!w.SupportsScreen||action is "request" or "resume"&&!ScreenLocal(w))||
                    key=="screenshot"&&!w.SupportsScreenshot||key=="audio"&&!w.SupportsMonitor||key=="terminal"&&!w.SupportsTerminal||key=="internet"&&!w.SupportsBoundInternet)
                    throw new InvalidOperationException("Quyền này không khả dụng trong phiên hiện tại.");
                var now=Json.Now;
                if(action=="cancel"){
                    if(accessAsk==null||accessAsk.Wire!=w||accessAsk.Key!=key)
                        throw new InvalidOperationException("Yêu cầu không còn chờ xác nhận.");
                    accessAsk=null;w.AccessRevision=Json.Id();
                }else{
                    var d=storage.Current.Paired.Single(t=>t.Kid==w.Kid);
                    DeviceAccess.Check(d,key,action,w.Via,msg.Is("confirmDisconnect"));
                    if(action=="request"){
                        if(accessAsk!=null&&accessAsk.Expires>now)throw new InvalidOperationException("PC đang chờ xử lý một yêu cầu quyền.");
                        if(accessClock.TryGetValue(w.Kid,out var last)&&now-last<15000)
                            throw new InvalidOperationException("Vui lòng đợi 15 giây giữa hai yêu cầu cấp quyền.");
                        foreach(var old in accessClock.Where(x=>now-x.Value>=15000).Select(x=>x.Key).ToArray())accessClock.Remove(old);
                        accessClock[w.Kid]=now;
                        w.AccessRevision=Json.Id();
                        accessAsk=prompt=new(Json.Id(),w,key,w.AccessRevision,now+90000);
                    }else{
                        // Check() only permits a resume of the same authenticated
                        // handset's own held grant, never a new grant.
                        WriteDevicePolicyLocked(w.Kid,key,action=="resume",action=="pause");
                    }
                }
            }
            if(action is "request" or "cancel"){SendOptions(w);Changed?.Invoke();}
            else AfterPolicy(w.Kid,key,action=="resume");
            if(Allowed(w))w.Send(new{kind="accessResult",key,rid,status=action});
            if(prompt!=null){_=ExpireAccess(prompt);AccessPrompt?.Invoke();}
        }catch(InvalidOperationException e){
            if(!Allowed(w))return;
            SendOptions(w);
            w.Send(new{kind="error",op="accessChange",rid,message=e.Message});
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException){
            if(Allowed(w))w.Send(new{kind="error",op="accessChange",rid,message="PC chưa lưu được thay đổi quyền."});
        }
    }
}
