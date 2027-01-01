using System.Collections.Concurrent;

namespace UmiLink;

// A slow chat never owns the whole scheduler. The caller keeps the source
// of truth (the encrypted ledger) and can pick up skipped chats next tick.
internal sealed class ScheduleLanes(int limit)
{
    private readonly HashSet<string> running=new();
    internal bool Any {get{lock(running)return running.Count!=0;}}
    internal bool TryRun(string thread,Func<Task> work)
    {
        lock(running)if(running.Count>=limit||!running.Add(thread))return false;
        _=Task.Run(async()=>{
            try{await work();}
            catch(Exception){/* Do not log text, or repeat an uncertain send. */}
            finally{lock(running)running.Remove(thread);}
        });
        return true;
    }
}

internal sealed partial class CodexEngine
{
    private readonly ConcurrentDictionary<string,(string QueueId,long After)> nextWake=new();
    // Bound process startup separately from generation. A long first batch
    // must not occupy every start slot while the other alarms are waiting.
    private static readonly int StartupLimit=Math.Clamp(Environment.ProcessorCount/2,2,6);
    private readonly SemaphoreSlim startingWriters=new(StartupLimit,StartupLimit);

    // Resuming a stored thread may start its queue immediately. Never wake
    // an incomplete page, an unknown manual input, or an untrusted job.
    internal static MessageSchedule.Job? ScheduledHead(string id,JsonElement queue,IEnumerable<MessageSchedule.Job> jobs)
    {
        if(queue.Get("data").ValueKind!=JsonValueKind.Array||queue.Get("nextCursor").ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))return null;
        var known=new Dictionary<string,MessageSchedule.Job>();
        foreach(var j in jobs.Where(j=>j.Thread==id&&j.State=="queued"&&!string.IsNullOrEmpty(j.QueueId)))
            if(!known.TryAdd(j.Id,j))return null;
        MessageSchedule.Job? head=null;
        var seen=new HashSet<string>();
        foreach(var row in queue.Values("data")){
            string client=row.Str("clientUserMessageId",100),key=row.Str("id",161);
            if(!known.Remove(client,out var job)||job.QueueId!=key||!seen.Add(key))return null;
            head??=job;
            if(job.Project!=head.Project||!string.Equals(job.Path,head.Path,StringComparison.OrdinalIgnoreCase))return null;
        }
        return head;
    }

    private MessageSchedule.Job? LiveHead(string id,JsonElement queue)
        =>QueueIntact(id,queue)?ScheduledHead(id,queue,QueuedWork().Where(CanDeliver)):null;

    private void TryWakeScheduled(string id,JsonElement queue)
    {
        if(localWriters.ContainsKey(id)||active.ContainsKey(id)||schedule?.HasDueInput(id)==true||LiveHead(id,queue) is not {} job)return;
        if(nextWake.TryGetValue(id,out var retry)&&retry.QueueId==job.QueueId&&Json.Now<retry.After||RecentlyActive(job))return;
        // A loaded Desktop already polls its queue. If it owns the writer,
        // leave it alone and retry only the wake-up (never queue/add).
        if(wakeups.TryRun(id,()=>WakeScheduled(job)))
            nextWake[id]=(job.QueueId,Json.Now+(Json.Now-job.Sent<20_000?8_000:30_000));
    }

    // A live question or an actively changing log means another connection
    // is still working. A crashed owner may leave an old task_started marker.
    // In that case Codex arbitrates its writer lock, never Umi Link.
    private bool RecentlyActive(MessageSchedule.Job job)
    {
        if(desktopCard?.Thread==job.Thread)return true;
        if(DesktopTurn(job.Thread)=="")return false;
        if(Json.Now-job.Sent<20_000)return true;
        return sessionFiles.TryGetValue(job.Thread,out var path)&&File.GetLastWriteTimeUtc(path)>DateTime.UtcNow.AddMinutes(-2);
    }

    private async Task WakeScheduled(MessageSchedule.Job job)
    {
        string id=job.Thread;
        var stop=stopQuestions.Token;
        bool Valid()=>StillQueued(job);
        if(!Valid()||localWriters.ContainsKey(id))return;
        if(await OfferToDesktop(job,stop))return;
        if(!Valid()||localWriters.ContainsKey(id)||RecentlyActive(job))return;
        await using var writer=new CodexRpc();
        var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ended=new SemaphoreSlim(0);
        string running="";
        bool registered=false,resumeSent=false;
        int slot=0;
        void ReleaseStartup()
        {
            if(Interlocked.Exchange(ref slot,0)==1)startingWriters.Release();
        }
        writer.Disconnected+=()=>ended.Release();
        writer.Event+=(method,data,request)=>{
            if(data.Str("threadId")!=id||!localWriters.TryGetValue(id,out var bound)||bound.Rpc!=writer){
                if(request.ValueKind!=JsonValueKind.Undefined)_=writer.Deny(request.Clone());
                return;
            }
            if(method=="turn/started"){
                Volatile.Write(ref running,data.Get("turn").Str("id"));
                started.TrySetResult();
                // A running turn can precede the resume reply by seconds. It
                // no longer needs a startup slot, even while awaiting input.
                ReleaseStartup();
            }
            try{OnEvent(writer,method,data,request);}
            finally{
                if(method=="turn/completed"){
                    // The RPC event pump invokes lifecycle callbacks in order.
                    if(Volatile.Read(ref running)==data.Get("turn").Str("id"))Volatile.Write(ref running,"");
                    ended.Release();
                }
            }
        };
        await startingWriters.WaitAsync(stop);
        Volatile.Write(ref slot,1);
        try{
            if(!Valid()||localWriters.ContainsKey(id))return;
            await writer.Start(storage.Dir);
            var folder=new Folder(job.Project,"",job.Path,false);
            if(!Valid()||!Directory.Exists(folder.Path))return;
            var target=(await writer.Request("thread/read",new{threadId=id,includeTurns=false},10)).Get("thread");
            if(!DesktopTarget(target,id,folder,DesktopLibrary.Home))return;
            TrackFile(target);
            using(await mutations.Enter(Projects().Any(f=>f.Id==job.Project)?id:"",stop)){
                if(!Valid()||RecentlyActive(job)||active.ContainsKey(id)||
                    !localWriters.TryAdd(id,new(writer,Scheduled:true)))return;
                registered=true;
                scopes[id]=job.Project;
                // A timer can fire before a phone has requested the sidebar
                // after boot. Make its already authorized project available.
                if(!Projects().Any(f=>f.Id==job.Project)&&storage.Current.Library)
                    listed=[..listed,folder with{Name=Json.SafeName(Path.GetFileName(folder.Path))}];
            }
            // Do not use the queue snapshot from before waiting for other
            // mutations. The user may have reordered, removed or added input.
            var queue=await writer.Request("thread/queue/list",new{threadId=id,limit=100},8);
            if(!Valid()||LiveHead(id,queue)!=job)return;
            // Preserve the original thread's saved model, permissions and
            // workspace. No fork, prompt replay, foreground switch or click.
            resumeSent=true;
            var resumed=await writer.Request("thread/resume",new{threadId=id,excludeTurns=true},20);
            if(!DesktopTarget(resumed.Get("thread"),id,folder,DesktopLibrary.Home))return;
            var model=resumed.Str("model",100);
            if(model!="")choices[id]=(model,resumed.Str("reasoningEffort",40),resumed.Str("serviceTier",32));

            // Some builds drain on resume. Only start the exact existing
            // submission on a build where it is still the verified idle head.
            await Task.WhenAny(started.Task,Task.Delay(140,stop));
            if(!started.Task.IsCompleted&&Valid()){
                var state=await writer.Request("thread/read",new{threadId=id,includeTurns=false},8);
                queue=await writer.Request("thread/queue/list",new{threadId=id,limit=100},8);
                if(!started.Task.IsCompleted&&state.Get("thread").Get("status").Str("type")=="idle"&&
                    DesktopTarget(state.Get("thread"),id,folder,DesktopLibrary.Home)&&LiveHead(id,queue)==job&&Valid())
                    await writer.Request("thread/queue/start",new{threadId=id,queuedSubmissionId=job.QueueId},12);
            }
        }
        finally{
            ReleaseStartup();
            if(registered){
                try{
                    // An acknowledgement can race turn/started, or be lost.
                    // Keep the process alive through the whole turn including
                    // approvals and the handoff to a second scheduled input.
                    // A consumed queue entry can disappear before turn/started
                    // arrives. Its absence must never shut down a starting writer.
                    if(resumeSent&&writer.Alive&&!started.Task.IsCompleted)
                        await Task.WhenAny(started.Task,Task.Delay(5000,stop));
                    while(writer.Alive&&started.Task.IsCompleted&&!stop.IsCancellationRequested){
                        if(Volatile.Read(ref running)!="")await ended.WaitAsync(stop);
                        await Task.Delay(250,stop);
                        if(Volatile.Read(ref running)=="")break;
                    }
                }finally{await RetireWriter(id,writer,!writer.Alive);}
            }
        }
    }
}
