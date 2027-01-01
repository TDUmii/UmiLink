namespace UmiLink;

// Short-lived, per-device receipt metadata. Never retain a request object,
// chat text, attachments, form values, choice challenges or error details.
internal sealed class DeliveryReceipts(Func<long>? clock=null)
{
    internal readonly record struct Scope(string Actor,string Client,string Operation,string Project,string Thread,string Ticket)
    {
        internal static Scope From(JsonElement p,string actor,bool query=false)=>new(actor,
            p.Str(query?"client":"rid",80),p.Str(query?"operation":"op",32),p.Str("project",40),
            p.Str("thread",110),p.Str("ticket",60));
        internal bool Valid=>Operation is "send" or "steer" or "decision"&&Guid.TryParseExact(Client,"D",out _);
    }
    internal sealed class Entry(Scope scope,bool desktop,bool remote,long until)
    {
        public Scope Key=>scope;
        public bool Desktop=>desktop;
        public bool Remote=>remote;
        public long Until=>until;
        private volatile object? result;
        private bool deferred;
        internal void EndRequest(){
            if(!deferred)Interlocked.CompareExchange(ref result,Status(scope,"unknown"),null);
        }
        internal object Read()=>result??Status(scope,"pending");
        internal void Record(object response)
        {
            var p=JsonSerializer.SerializeToElement(response,Json.Options);
            if(p.Str("rid",80)!=scope.Client)return;
            var rid=scope.Client;
            var kind=p.Str("kind",32);
            if(kind is "error" or "deliveryState"){
                Interlocked.CompareExchange(ref result,Status(scope,"unknown"),null);
                return;
            }
            if(scope.Operation=="decision"){
                if(kind=="decisionAck"&&scope.Ticket!=""&&scope.Ticket==p.Str("ticket",60))
                    result=new{kind,rid,ticket=scope.Ticket,accepted=p.Is("accepted")};
                return;
            }
            string thread=p.Str("thread",110),project=p.Str("project",40);
            if(thread==""||project!=scope.Project)return;
            if(kind=="accepted"&&p.Is("steering")){deferred=true;return;}
            if(kind=="accepted")
                result=new{kind,rid,project,thread,desktop=p.Is("desktop"),queued=p.Is("queued"),steer=p.Is("steer"),parallel=p.Is("parallel"),inherited=p.Is("inherited")};
            if(kind=="steerResult")
                result=new{kind,rid,project,thread,result=p.Str("result",32)};
        }
    }
    private static object Status(Scope s,string state)=>new{kind="deliveryState",rid=s.Client,ticket=s.Ticket,state};
    private readonly Dictionary<(string Actor,string Client),Entry> rows=new();
    private long Now=>clock?.Invoke()??Environment.TickCount64;
    internal Entry? Begin(Scope key,bool desktop,bool remote)
    {
        if(!key.Valid)return null;
        lock(rows){
            var now=Now;
            var id=(key.Actor,key.Client);
            if(rows.TryGetValue(id,out var existing)&&existing.Until>now)return null;
            if(rows.Count>=1024){
                foreach(var item in rows.Where(k=>k.Value.Until<=now).ToArray())rows.Remove(item.Key);
                if(rows.Count>=1024)rows.Remove(rows.MinBy(k=>k.Value.Until).Key);
            }
            return rows[id]=new Entry(key,desktop,remote,now+600_000);
        }
    }
    internal object Lookup(Scope key,bool desktopAllowed)
    {
        lock(rows){
            if(key.Valid&&rows.TryGetValue((key.Actor,key.Client),out var row)&&row.Key==key&&
                row.Until>Now&&(!row.Desktop||desktopAllowed))return row.Read();
        }
        return Status(key,"unknown");
    }
    internal void Revoke(string actor,bool remoteOnly)
    {
        lock(rows){
            foreach(var p in rows.Where(p=>p.Key.Actor==actor&&(!remoteOnly||p.Value.Remote)).ToArray())rows.Remove(p.Key);
        }
    }
}
