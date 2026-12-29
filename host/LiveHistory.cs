using System.Security.Cryptography;
using Part=UmiLink.CodexEngine.PartView;

namespace UmiLink;

// One short-lived subscription per authenticated viewer. The watch is a
// one-shot invalidation, not a content stream. The next normal, authorized
// read renews it. Only fingerprints of displayed rows are kept here.
internal sealed class LiveHistory:IDisposable
{
    internal const int IntervalMs=120,LeaseMs=32_000;
    internal sealed record Reuse(string Baseline,int Start,int Count);
    internal sealed record Page(Part[] Rows,Reuse? Reuse,bool Live);
    private sealed record Frame(string Rid,string[] Fingerprints);
    private sealed class View(string rid,string project,string thread,string path,string mark,long until,
        Frame? snapshot,Func<bool> allowed,Action<object> notify)
    {
        internal readonly string Rid=rid,Project=project,Thread=thread,Path=path,Mark=mark;
        internal readonly Frame? Snapshot=snapshot;
        internal readonly long Until=until;
        internal readonly Func<bool> Allowed=allowed;
        internal readonly Action<object> Notify=notify;
        internal bool Signalled;
    }
    private readonly object gate=new();
    private readonly Dictionary<string,View> views=new(StringComparer.Ordinal);
    private readonly System.Threading.Timer? timer;
    private readonly Func<long> elapsed;
    private int polling;
    private bool disposed;

    internal LiveHistory(Func<long>? clock=null)
    {
        elapsed=clock??(()=>Environment.TickCount64);
        if(clock==null)timer=new System.Threading.Timer(_=>Poll(),null,Timeout.Infinite,Timeout.Infinite);
    }
    private static string Fingerprint(Part part)=>Convert.ToHexString(SHA256.HashData(Json.Bytes(part)));
    private static Reuse? SharedPrefix(Frame? old,string[] next,string baseline)
    {
        if(old==null||old.Rid!=baseline||next.Length==0)return null;
        // When Codex advances to the next page of turns, the old first rows
        // can drop out. Reuse only a contiguous, exact match, including all
        // presentation fields (tool status, attachment count and timings).
        int start=Array.IndexOf(old.Fingerprints,next[0]);
        if(start<0)return null;
        int n=1;
        while(n<next.Length&&start+n<old.Fingerprints.Length&&next[n]==old.Fingerprints[start+n])n++;
        return new Reuse(baseline,start,n);
    }
    internal Page Observe(string actor,string rid,string project,string thread,string? file,string mark,
        Part[]? rows,string baseline,Func<bool> allowed,Action<object> send)
    {
        var full=new Page(rows??[],null,false);
        if(file==null||mark.Length!=24||!Guid.TryParseExact(rid,"D",out _)||actor==""||!allowed())return full;
        var frame=rows==null?null:new Frame(rid,Array.ConvertAll(rows,Fingerprint));
        lock(gate){
            if(disposed||!allowed())return full;
            var now=elapsed();
            views.TryGetValue(actor,out var prior);
            var saved=prior!=null&&prior.Until>now&&prior.Thread==thread&&prior.Project==project&&prior.Path==file?prior.Snapshot:null;
            var reuse=frame==null?null:SharedPrefix(saved,frame.Fingerprints,baseline);
            bool first=views.Count==0;
            views[actor]=new(rid,project,thread,file,mark,now+LeaseMs,frame??saved,allowed,send);
            if(first)timer?.Change(IntervalMs,IntervalMs);
            return new Page(reuse==null?full.Rows:full.Rows[reuse.Count..],reuse,true);
        }
    }
    internal int Count {get{lock(gate)return views.Count;}}
    internal void Forget(string actor,string rid)
    {
        lock(gate){
            if(!disposed&&views.TryGetValue(actor,out var view)&&view.Rid==rid){
                views.Remove(actor);
                if(views.Count==0)timer?.Change(Timeout.Infinite,Timeout.Infinite);
            }
        }
    }
    internal void ForgetThread(string id)
    {
        lock(gate){
            foreach(var actor in views.Where(item=>item.Value.Thread==id).Select(item=>item.Key).ToArray())views.Remove(actor);
            if(views.Count==0&&!disposed)timer?.Change(Timeout.Infinite,Timeout.Infinite);
        }
    }
    internal void Reset()
    {
        lock(gate){views.Clear();if(!disposed)timer?.Change(Timeout.Infinite,Timeout.Infinite);}
    }
    internal void Poll()
    {
        if(Interlocked.Exchange(ref polling,1)!=0)return;
        try{
            KeyValuePair<string,View>[] active;
            lock(gate)active=views.ToArray();
            foreach(var (actor,view) in active){
                try{
                    if(view.Until<=elapsed()||!view.Allowed()){Forget(actor,view.Rid);continue;}
                    if(view.Signalled||ActivityView.Stamp(view.Path)==view.Mark)continue;
                    lock(gate){
                        if(disposed||views.GetValueOrDefault(actor)!=view)continue;
                        view.Signalled=true;
                    }
                    // A late packet carries no title, path, content or thread id.
                    // The UI ignores notifications for old or closed watches.
                    if(view.Allowed())view.Notify(new {kind="historyChanged",watch=view.Rid});
                }catch(Exception){Forget(actor,view.Rid);}
            }
        }finally{Volatile.Write(ref polling,0);}
    }
    public void Dispose()
    {
        lock(gate){disposed=true;views.Clear();timer?.Dispose();}
    }
}
