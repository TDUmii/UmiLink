using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace UmiLink;

// A receipt from queue/add is not a turn receipt. Remember only input we
// submitted in this process. Never reconstruct a manual send after a restart,
// write it to the alarm ledger, or infer ownership from a preview or title.
internal sealed class QueuedInputs
{
    private readonly ConcurrentDictionary<string,Entry> entries=new();
    internal const long Lifetime=3600_000;
    internal sealed class Entry(MessageSchedule.Job row,string fingerprint,bool timer,int revision,bool steer,bool desktopFirst)
    {
        internal MessageSchedule.Job Row {get;}=row;
        internal bool Timer {get;}=timer;
        internal int Revision {get;}=revision;
        private int invoked=steer&&row.ExpectedTurn!=""?0:1;
        internal bool CanSteer=>Volatile.Read(ref invoked)==0;
        internal bool Reserve()=>Interlocked.CompareExchange(ref invoked,1,0)==0;
        // A foreground request belongs to one fresh, direct submission.
        // A later retry may wake the original queue, never raise a window again.
        private int offered;
        internal bool WantsDesktop(long now)=>desktopFirst&&!Timer&&Row.ExpectedTurn==""&&
            now-Row.Sent is >=0 and <8000&&Volatile.Read(ref offered)==0;
        internal bool OfferDesktop(long now)=>WantsDesktop(now)&&Interlocked.CompareExchange(ref offered,1,0)==0;
        internal bool Matches(JsonElement item)=>item.Str("id",161)==Row.QueueId&&
            item.Str("clientUserMessageId",100)==Row.Id&&Fingerprint(item.Get("input"))==fingerprint;
    }
    // Compare content as well as both IDs. Desktop can edit an existing row
    // in place. Keep neither the text nor the JPEG while a question is open.
    internal static string Fingerprint(JsonElement input)
    {
        if(input.ValueKind!=JsonValueKind.Array||input.GetArrayLength() is <1 or >10)return "";
        var first=input[0];
        string text=first.Str("text",24001),image="";
        if(first.Str("type")!="text"||text.Length is 0 or >24000||first.Values("text_elements").Any())return "";
        int start=1;
        if(input.GetArrayLength()>1&&input[1].Str("type")=="image"){
            var second=input[1];
            image=second.Str("url",1_000_024);
            if(second.Str("type")!="image"||!image.StartsWith("data:image/jpeg;base64,",StringComparison.Ordinal)||
                image.Length>1_000_023||second.Str("fileId")!=""||second.Str("detail")!="")return "";
            start++;
        }
        if(input.GetArrayLength()-start>8)return "";
        var parts=new List<string>{text,image};
        for(int i=start;i<input.GetArrayLength();i++){
            var entry=input[i];
            string kind=entry.Str("type"),name=entry.Str("name",121),path=entry.Str("path",4097);
            if(kind is not ("skill" or "mention")||name.Length is 0 or >120||path.Length is 0 or >4096||
                (kind=="mention"?!(path.StartsWith("app://",StringComparison.Ordinal)||path.StartsWith("plugin://",StringComparison.Ordinal))
                    :!path.EndsWith("SKILL.md",StringComparison.OrdinalIgnoreCase)))return "";
            parts.Add(kind);parts.Add(name);parts.Add(path);
        }
        var bytes=Json.Bytes(parts);
        try{return Convert.ToHexString(SHA256.HashData(bytes));}
        finally{Array.Clear(bytes);}
    }
    internal static string Recover(JsonElement queue,string client,object[] input)
    {
        if(!Guid.TryParseExact(client,"D",out _)||queue.Get("nextCursor").ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))return "";
        var matches=queue.Values("data").Where(row=>row.Str("clientUserMessageId",100)==client).Take(2).ToArray();
        if(matches.Length!=1)return "";
        var key=matches[0].Str("id",161);
        var digest=Fingerprint(matches[0].Get("input"));
        return key.Length is >0 and <=160&&digest!=""&&digest==Fingerprint(JsonSerializer.SerializeToElement(input,Json.Options))?key:"";
    }
    internal static MessageSchedule.Job Direct(string id,string owner,Folder folder,string thread,bool remote,
        string queueId,string turn,long now)=>new(id,owner,folder.Id,folder.Path,thread,"",now,Json.Id(),remote,
            "queued",now,now,queueId,turn);
    internal Entry? Track(MessageSchedule.Job row,object[] input,bool timer,int epoch,bool steer,bool desktopFirst=false)
    {
        if(row.State!="queued"||row.QueueId.Length is 0 or >160||row.Text!=""||entries.Count>=128)return null;
        string digest=Fingerprint(JsonSerializer.SerializeToElement(input,Json.Options));
        if(digest=="")return null;
        var entry=new Entry(row,digest,timer,epoch,steer,desktopFirst);
        return entries.TryAdd(row.Id,entry)?entry:null;
    }
    internal Entry? Find(string id)=>entries.GetValueOrDefault(id);
    internal void Forget(Entry entry)=>entries.TryRemove(new KeyValuePair<string,Entry>(entry.Row.Id,entry));
    internal void Clear()=>entries.Clear();
    internal void Revoke(string owner,bool remoteOnly)
    {
        foreach(var entry in entries.Values)
            if(entry.Row.Owner==owner&&(!remoteOnly||entry.Row.Remote))Forget(entry);
    }
    internal Entry[] Snapshot(long now,int revision)
    {
        foreach(var entry in entries.Values)
            if(entry.Revision!=revision||now-entry.Row.Sent>=Lifetime)Forget(entry);
        return entries.Values.ToArray();
    }
}

internal sealed partial class CodexEngine
{
    private readonly QueuedInputs trackedInputs=new();
    private void SignalQueue()
    {
        try{checkQueue.Release();}catch(SemaphoreFullException){/* Check already requested. */}
    }
    private void TrackDirect(string id,string client,Folder f,string actor,bool remote,string key,string turn,object[] inputs,bool steer,bool desktopFirst=false)
    {
        var row=QueuedInputs.Direct(client,actor,f,id,remote,key,turn,Json.Now);
        if(trackedInputs.Track(row,inputs,false,Volatile.Read(ref revision),steer,desktopFirst)!=null)SignalQueue();
    }
    private bool Live(QueuedInputs.Entry entry)=>trackedInputs.Find(entry.Row.Id)==entry&&
        entry.Revision==Volatile.Read(ref revision)&&Json.Now-entry.Row.Sent<QueuedInputs.Lifetime&&CanDeliver(entry.Row)&&
        (!entry.Timer||schedule?.Queued(entry.Row.Id,entry.Row.QueueId)==true);
    private bool StillQueued(MessageSchedule.Job job)
    {
        var tracked=trackedInputs.Find(job.Id);
        if(tracked is {Timer:false})return tracked.Row==job&&Live(tracked);
        return CanDeliver(job)&&schedule?.Queued(job.Id,job.QueueId)==true;
    }
    private MessageSchedule.Job[] QueuedWork()
    {
        var recent=trackedInputs.Snapshot(Json.Now,Volatile.Read(ref revision));
        var jobs=schedule?.View(WindowsOwner)??[];
        foreach(var e in recent)
            if(e.Timer&&!jobs.Any(j=>j.Id==e.Row.Id&&j.State=="queued"&&j.QueueId==e.Row.QueueId))trackedInputs.Forget(e);
        return jobs.Where(j=>j.State=="queued"||j.State=="review"&&Json.Now-j.Changed<3600000)
            .Concat(recent.Where(e=>!e.Timer&&Live(e)).Select(e=>e.Row)).ToArray();
    }
    private bool QueueIntact(string id,JsonElement queue)
    {
        foreach(var item in queue.Values("data")){
            var e=trackedInputs.Find(item.Str("clientUserMessageId",100));
            if(e!=null&&(e.Row.Thread!=id||!Live(e)||!e.Matches(item)))return false;
        }
        return true;
    }
}
