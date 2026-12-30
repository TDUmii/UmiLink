namespace UmiLink;

// This one-use approval lives on the requesting wire. It cannot enter the
// Windows sleep/shutdown queue, even when a Codex task is running.
internal sealed record YogaApproval(string Rid,string Token,long Expires,string Revision,YogaBook.Binding Target);

internal sealed partial class LinkServer
{
    internal YogaBook? Yoga { get; init; }
    private async Task YogaMessage(Wire wire,JsonElement p)
    {
        string rid=p.Str("rid",80),op=p.Str("op",32);
        if(rid.Length==0||p.Str("rid",81).Length>80)return;
        const string action=YogaBook.SleepAction;
        try{
            var yoga=Yoga;
            var target=yoga?.Bound;
            var revision=wire.AccessRevision;
            var key=storage.Current.Paired.FirstOrDefault(t=>t.Kid==wire.Kid)?.PowerKey;
            bool AllowedNow()=>!exit.IsCancellationRequested&&wire.SupportsControls&&HasPower(wire)&&Usb&&
                !Power.Waiting&&wire.AccessRevision==revision&&!string.IsNullOrEmpty(key)&&
                ReferenceEquals(yoga?.Bound,target)&&storage.Current.Paired.Any(d=>d.Kid==wire.Kid&&d.PowerKey==key);
            if(yoga==null||target==null||!AllowedNow())
                throw new InvalidOperationException("Kiểm tra liên kết Yoga Book, USB và quyền Nguồn PC.");
            if(op=="powerPrepare"){
                var approval=new YogaApproval(rid,Json.Id(),Json.Now+60000,revision,target);
                lock(guard){
                    if(!AllowedNow())return;
                    wire.YogaPending=approval;
                }
                wire.Send(new{kind="powerChallenge",rid,action,approval.Token,approval.Expires});
                return;
            }
            bool sleep=op=="powerConfirm";
            if(sleep){
                YogaApproval? approval;
                lock(guard){approval=wire.YogaPending;wire.YogaPending=null;}
                if(approval==null||approval.Rid!=rid||approval.Token!=p.Str("token",64)||approval.Expires<=Json.Now||
                   approval.Revision!=revision||!ReferenceEquals(approval.Target,target)||
                   !PowerProof.Verify(key!,storage.Key,wire.Kid,action,approval.Token,p.Str("signature",150)))
                    throw new InvalidOperationException("Xác nhận Yoga Book không hợp lệ hoặc đã hết hạn.");
            }else{
                if(op!="yogaStatus")return;
                var now=Environment.TickCount64;
                lock(guard){
                    if(wire.LastYogaRead!=0&&now-wire.LastYogaRead<700)
                        throw new InvalidOperationException("Vui lòng đợi một giây rồi kiểm tra lại.");
                    wire.LastYogaRead=now;
                }
            }
            var result=await yoga.Inspect(target,sleep,AllowedNow);
            if(!AllowedNow())return;
            wire.Enqueue(Json.Bytes(new {kind="yogaState",rid,result.State,result.Changed}),AllowedNow);
            if(result.Changed)Notify?.Invoke(wire.Name+" · Yoga Book đã ngủ qua USB.");
        }catch(InvalidOperationException e){
            if(Allowed(wire))wire.Send(new{kind="powerError",rid,message=e.Message});
        }
    }
}
