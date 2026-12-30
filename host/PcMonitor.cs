namespace UmiLink;

// Only the local Windows shell can change presentation. No CSS, URLs, file
// names or executable templates are accepted or sent to a handset.
internal sealed record DeskDesign(string Layout,string Base,string Primary,string Secondary)
{
    internal static readonly DeskDesign Default=new("orbit","#0D111A","#57E2C6","#B69FFF");
    private static bool Color(string? s)=>s is {Length:7}&&s[0]=='#'&&s.Skip(1).All(char.IsAsciiHexDigit);
    internal static DeskDesign Safe(DeskDesign? value)=>value!=null&&
        value.Layout is "orbit" or "wave" or "led" or "type" or "clock"&&
        Color(value.Base)&&Color(value.Primary)&&Color(value.Secondary)?value:Default;
    internal static DeskDesign Parse(JsonElement p)
    {
        var d=new DeskDesign(p.Str("layout",12),p.Str("base",8),p.Str("primary",8),p.Str("secondary",8));
        if(Safe(d)!=d)throw new InvalidOperationException("Kiểu hiển thị hoặc màu chưa hợp lệ.");
        return d;
    }
}

// Pull only. The server does not maintain a periodic sampler, a screen stream
// or a history. The next request is made by a visible, unlocked phone.
internal sealed class MonitorSession
{
    internal readonly string Scope=Json.Id();
    internal volatile string MusicRequest="";
    internal readonly ShotTicket Shot=new();
    private long lastRead=-1000,lastWrite=-1000,validUntil;
    private string ticket="",revision="";
    private AudioSnapshot? observed;

    internal bool Accept(bool write,long now)
    {
        if(write){if(now-lastWrite<150)return false;lastWrite=now;}
        else{if(now-lastRead<650)return false;lastRead=now;}
        return true;
    }
    internal string Observe(AudioSnapshot current,string access,long now)
    {
        if(observed!=current||revision!=access||validUntil<now){
            observed=current;revision=access;ticket=Json.Id();
        }
        validUntil=now+12000;
        return ticket;
    }
    internal AudioSnapshot? Take(string token,string access,long now)
    {
        if(token.Length!=24||token!=ticket||revision!=access||now>validUntil)return null;
        var snapshot=observed;ticket="";observed=null;return snapshot;
    }
}

internal sealed partial class LinkServer
{
    private readonly PcSensors sensors=new();
    internal IWindowsAudio Audio { get; init; }=new WindowsAudio();
    private readonly object audioGate=new();
    private bool CanAdjust(Wire w,string revision)=>w.AccessRevision==revision&&Allowed(w)&&
        storage.Current.Paired.Any(t=>t.Kid==w.Kid&&t.Audio);
    private void MonitorMessage(Wire w,JsonElement p)
    {
        var session=w.Monitor;
        bool write=p.Str("op")=="audioSet";
        var rid=p.Str("rid",81);
        if(!w.SupportsControls||!w.SupportsMonitor||!Guid.TryParseExact(rid,"D",out _)||
           p.Str("scope",25)!=session.Scope||p.TryGetProperty("kid",out _))return;
        void Reject(string message){
            if(Allowed(w))w.Send(new{kind="monitorError",scope=session.Scope,rid,message});
        }
        lock(session){
            if(!Allowed(w))return;
            if(!session.Accept(write,Environment.TickCount64)){
                if(write)Reject("Đợi một chút rồi điều chỉnh lại.");
                return;
            }
            string revision=w.AccessRevision;
            if(write&&!CanAdjust(w,revision)){Reject("Cần cấp quyền Âm thanh PC cho điện thoại này.");return;}
            try{
                // A hidden tile need not wake its provider. Older readers
                // omit the three filters and retain their existing behaviour.
                bool Requested(string field)=>p.Get(field).ValueKind!=JsonValueKind.False;
                var vitals=storage.Current.ShareMonitor&&Requested("metrics")?sensors.Read():null;
                object? audio=null;
                string problem="";
                if((write||Requested("audio"))&&CanAdjust(w,revision)){
                    lock(audioGate){
                        if(write){
                            var command=AudioChange.Parse(p);
                            var observed=session.Take(p.Str("ticket",25),revision,Environment.TickCount64);
                            // The check at commit is serialized with revocation, forgetting
                            // the phone and replacing a session. Never retry a mute gesture.
                            bool Authorized(Func<bool> apply){lock(guard)return CanAdjust(w,revision)&&apply();}
                            if(command==null||observed==null||!Audio.Apply(command,observed,Authorized)){
                                Reject("Âm thanh đã thay đổi. Kiểm tra lại trên điện thoại.");return;
                            }
                            var result=Audio.Read();
                            var endpoint=command.Capture?result.Mic:result.Speaker;
                            var before=command.Capture?observed.Mic:observed.Speaker;
                            if(endpoint==null||endpoint.Id!=before?.Id||
                               (command.Target=="volume"?Math.Abs(endpoint.Volume-command.Value)>1:endpoint.Muted!=(command.Value==1)))
                                problem="Windows chưa xác nhận thay đổi âm thanh.";
                            audio=result.View(session.Observe(result,revision,Environment.TickCount64));
                        }else{
                            var result=Audio.Read();
                            audio=result.View(session.Observe(result,revision,Environment.TickCount64));
                        }
                    }
                }else if(write){Reject("Quyền âm thanh đã thay đổi.");return;}
                lock(guard){
                    if(!Allowed(w)||revision!=w.AccessRevision)return;
                    var shotTicket=Requested("screenshot")&&CanCapture(w,revision)?session.Shot.Offer(revision,Environment.TickCount64):null;
                    var share=storage.Current.ShareMonitor&&vitals!=null;
                    w.Enqueue(Json.Bytes(new{kind="monitorSample",scope=session.Scope,rid,shotTicket,
                        vitals=share?vitals:null,audio=CanAdjust(w,revision)?audio:null,problem}),
                        ()=>Allowed(w)&&revision==w.AccessRevision&&(!share||storage.Current.ShareMonitor));
                    if(!write){
                        session.MusicRequest=p.Is("music")&&CanShareMusic(w,revision)?rid:"";
                        if(session.MusicRequest!="")_=SendMusic(w,revision,rid);
                    }
                }
            }catch(Exception e)when(e is not OutOfMemoryException){
                Reject("Chưa đọc được thông số Windows. Hãy kiểm tra lại.");
            }
        }
    }
}
