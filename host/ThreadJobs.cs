using System.Collections.Concurrent;
using System.Security.Cryptography;
using Job=UmiLink.ThreadJobBook.Job;

namespace UmiLink;

internal sealed partial class CodexEngine
{
    private readonly ThreadJobBook? threadJobs=OpenThreadJobs(storage.Dir);
    private readonly SemaphoreSlim batchLane=new(1,1);
    private readonly object batchGate=new();
    private readonly ConcurrentDictionary<string,string> changingThreads=new();
    private readonly ConcurrentDictionary<string,byte> recheckingJobs=new();
    private readonly HashSet<string> batchTargets=[];
    private readonly ConcurrentDictionary<string,long> lastReceiptCheck=new();
    public event Action<string,object>? ThreadJobUpdate;
    internal bool ThreadBatchBusy=>threadJobs?.Running().Length>0;
    private static ThreadJobBook? OpenThreadJobs(string dir)
    {
        try{return new(dir);}
        catch(Exception e)when(e is IOException or InvalidDataException or UnauthorizedAccessException or CryptographicException or JsonException){return null;}
    }
    private object JobView(Job j)
    {
        var visible=Projects().Select(f=>f.Id).ToHashSet();
        var problems=j.Issues.Where(i=>i.Code!="sending").OrderBy(i=>i.Index).Select(i=>{
            bool current=visible.Contains(i.Project)&&scopes.GetValueOrDefault(i.Thread)==i.Project;
            return new{index=i.Index,code=i.Code,error=ThreadVerification.Message(i.Code),
                title=current?threadTitles.GetValueOrDefault(i.Thread,""):""};
        }).ToArray();
        return new{j.Id,j.Action,j.Total,j.Success,j.Finished,j.Complete,j.Phase,j.Reason,j.Alert,j.Seen,j.Sequence,
            j.Created,j.Changed,j.Uncertain,problems};
    }
    private void PublishJob(Job? job,bool checking=false)
    {
        if(job==null||!Authorized(job.Owner,job.Remote)||threadJobs?.Find(job.Owner,job.Id)==null)return;
        try{ThreadJobUpdate?.Invoke(job.Owner,new{kind="threadJob",rid=job.Id,job=JobView(job),checking});}
        catch(Exception){/* The authenticated owner can read the receipt on reconnect. */}
    }
    private void StartThreadBatch(string actor,string rid,string action,ThreadChoice[] items,bool remote,bool alert,int version,
        Func<bool> permit,Action<object> send)
    {
        var book=threadJobs??throw new InvalidOperationException("Không đọc được kết quả tác vụ. Chưa gửi lệnh.");
        Job job;bool fresh;
        lock(batchGate){
            if(!permit())throw PermissionRequired();
            if(book.Find(actor,rid)==null){
                if(Volatile.Read(ref managing)!=0)throw new InvalidOperationException("Chờ điện thoại khác xử lý xong danh sách.");
                if(items.Any(i=>batchTargets.Contains(i.Thread)))throw new InvalidOperationException("Có hội thoại trong một tác vụ đang chạy. Hãy bỏ chọn hội thoại đó.");
                if(items.Any(i=>scopes.GetValueOrDefault(i.Thread)!=i.Project||!Projects().Any(f=>f.Id==i.Project)))
                    throw new InvalidOperationException("Danh sách đã thay đổi. Hãy làm mới trước khi xác nhận.");
                if(sends.Count>2048)foreach(var entry in sends.Where(x=>x.Value<Json.Now-3600000))sends.TryRemove(entry.Key,out _);
                if(!sends.TryAdd("manage:"+rid,Json.Now))throw new InvalidOperationException("Yêu cầu đã được nhận trước đó.");
            }
            try{(job,fresh)=book.Create(actor,rid,action,items,remote,alert&&action=="delete");}
            catch{if(book.Find(actor,rid)==null)sends.TryRemove("manage:"+rid,out _);throw;}
            if(fresh)foreach(var item in items)batchTargets.Add(item.Thread);
        }
        // The durable receipt is the acceptance boundary. Neither work nor
        // callbacks below hold a reference to the submitting phone's wire.
        if(fresh)_=Task.Run(()=>RunThreadBatch(job,items,version));
        if(permit())send(new{kind="threadJob",rid,job=JobView(job)});
    }
    internal void StopRestrictedBatches()
    {
        if(threadJobs==null)return;
        foreach(var j in threadJobs.Running())
            if(storage.Current.Paused||!Authorized(j.Owner,j.Remote))PublishJob(threadJobs.Stop(j.Owner,j.Id,"access"));
    }
    private async Task RunThreadBatch(Job original,ThreadChoice[] items,int version)
    {
        var book=threadJobs!;
        bool entered=false;
        var job=original;
        var changed=new ConcurrentQueue<ThreadChoice>();
        var reason="";
        bool Permit()=>!stopQuestions.IsCancellationRequested&&status=="ready"&&!storage.Current.Paused&&
            version==Volatile.Read(ref revision)&&Authorized(original.Owner,original.Remote)&&
            book.Find(original.Owner,original.Id)?.Phase=="running";
        try{
            await batchLane.WaitAsync(stopQuestions.Token);entered=true;
            var started=book.Start(original);
            if(started==null||started.Complete)return;
            job=started;
            PublishJob(job);
            if(!Permit()){reason="access";return;}
            // A dedicated Codex connection keeps slow library work off chat
            // and scheduled sends. Bound independent archived reads/deletes.
            using var client=new CodexRpc();
            await client.Start(storage.Dir);
            int parallel=job.Action=="delete"&&items.All(i=>i.Archived)?2:1;
            int next=-1;
            long lastProgress=0;
            async Task Consume(){
                while(Permit()){
                    int index=Interlocked.Increment(ref next);
                    if(index>=items.Length)break;
                    var item=items[index];
                    bool reserved=false;
                    await mutations.WaitAsync(stopQuestions.Token);
                    try{
                        if(!Permit())break;
                        reserved=changingThreads.TryAdd(item.Thread,job.Id);
                    }finally{mutations.Release();}
                    string code="busy";
                    try{
                        if(reserved){
                            bool Claim()=>book.Begin(job,index,item)?.Phase=="running";
                            code=await ChangeThread(job.Action,item,Permit,client,Claim,_=>PublishJob(book.Find(job.Owner,job.Id),true));
                        }
                        if(code==""){
                            changed.Enqueue(item);
                            Broadcast?.Invoke(new{kind="threadChanged",action=job.Action,thread=item.Thread,project=item.Project,batch=true});
                        }
                        var current=book.Result(job,index,item,code);
                        var now=Environment.TickCount64;
                        if(current!=null&&(current.Finished==1||now-Interlocked.Read(ref lastProgress)>=280)){
                            Interlocked.Exchange(ref lastProgress,now);PublishJob(current);
                        }
                    }finally{if(reserved)changingThreads.TryRemove(item.Thread,out _);}
                }
            }
            await Task.WhenAll(Enumerable.Range(0,parallel).Select(_=>Consume()));
            if(!Permit())reason="access";
            if(Permit()&&book.Find(job.Owner,job.Id) is {Uncertain:>0} pendingJob){
                PublishJob(pendingJob,true);
                await VerifyOnly(pendingJob,Permit);
            }
        }
        catch(OperationCanceledException){reason="interrupted";}
        catch(Exception){reason="interrupted";}
        finally{
            try{
                var final=book.Finish(original,reason);
                if(!changed.IsEmpty)Broadcast?.Invoke(new{kind="threadListChanged"});
                PublishJob(final);
            }catch(Exception){/* Persisted in-flight items will be verified, not repeated. */}
            lock(batchGate)foreach(var item in items)batchTargets.Remove(item.Thread);
            if(entered)batchLane.Release();
        }
    }
    private async Task VerifyOnly(Job job,Func<bool> allowed)
    {
        bool changed=false;
        foreach(var issue in job.Issues.Where(x=>x.Code=="verify")){
            if(!allowed()||!Authorized(job.Owner,job.Remote)||storage.Current.Paused)break;
            var folder=Projects().FirstOrDefault(f=>f.Id==issue.Project);
            if(folder==null||scopes.TryGetValue(issue.Thread,out var known)&&known!=issue.Project)continue;
            try{
                if(await ThreadVerification.Check(rpc,job.Action,issue.Thread,folder)&&allowed()){
                    var next=threadJobs!.Confirm(job,issue);
                    if(next==null)break;
                    CompleteChange(job.Action,issue.Thread);changed=true;
                    Broadcast?.Invoke(new{kind="threadChanged",thread=issue.Thread,project=issue.Project,action=job.Action,batch=true});
                }
            }catch(Exception){/* Remain unconfirmed. Never infer success from a transport error. */}
        }
        if(changed)Broadcast?.Invoke(new{kind="threadListChanged"});
    }
    private async Task ReconcileAfterReconnect(Job job)
    {
        if(threadJobs==null||!recheckingJobs.TryAdd(job.Id,0))return;
        try{
            bool Allowed()=>!stopQuestions.IsCancellationRequested&&status=="ready"&&!storage.Current.Paused&&
                Authorized(job.Owner,job.Remote)&&threadJobs.Find(job.Owner,job.Id) is {Complete:true,Uncertain:>0};
            if(!Allowed())return;
            if(lastReceiptCheck.Count>=ThreadJobBook.HistoryLimit)
                foreach(var pair in lastReceiptCheck.Where(x=>Json.Now-x.Value>30_000))lastReceiptCheck.TryRemove(pair.Key,out _);
            if(lastReceiptCheck.TryGetValue(job.Id,out var last)&&Json.Now-last<30_000)return;
            if(!job.Issues.Any(i=>i.Code=="verify"&&Projects().Any(f=>f.Id==i.Project)))return;
            lastReceiptCheck[job.Id]=Json.Now;
            await VerifyOnly(job,Allowed);
            var updated=threadJobs.Find(job.Owner,job.Id);
            if(updated!=null&&updated.Sequence>job.Sequence)PublishJob(updated);
        }catch(Exception){/* A reconnect can retry the read; it can never resend the operation. */}
        finally{recheckingJobs.TryRemove(job.Id,out _);}
    }
    private async Task ThreadJobsCommand(JsonElement p,string actor,bool remote,string rid,Func<bool> allowed,Action<object> send)
    {
        var book=threadJobs??throw new InvalidOperationException("Chưa đọc được tác vụ trên PC.");
        bool Permit()=>allowed()&&Authorized(actor,remote);
        if(!Permit())throw PermissionRequired();
        string verb=p.Str("action",20),key=p.Str("job",64);
        if(verb=="list"){
            var owned=book.View(actor).Where(j=>Authorized(actor,j.Remote)).ToArray();
            if(Permit())send(new{kind="threadJobs",rid,jobs=owned.Select(JobView).ToArray()});
            // Lost responses and PC restarts may leave in-flight IDs. Recover
            // their receipts passively on reconnect, bounded to the actor.
            if(status=="ready"&&!storage.Current.Paused&&Permit()){
                foreach(var item in owned.Where(j=>j.Complete&&j.Uncertain>0).Take(2))
                    _=ReconcileAfterReconnect(item);
            }
            return;
        }
        var current=book.Find(actor,key);
        if(current==null||!Authorized(actor,current.Remote))throw new InvalidOperationException("Không tìm thấy tác vụ của thiết bị này.");
        if(verb=="stop")current=book.Stop(actor,key);
        else if(verb=="seen")current=book.Seen(actor,key);
        else if(verb=="verify"&&current.Complete&&current.Uncertain>0){
            if(!recheckingJobs.TryAdd(key,0))throw new InvalidOperationException("PC đang kiểm tra nhóm này.");
            try{
                await VerifyOnly(current,Permit);
                current=book.Find(actor,key);
            }finally{recheckingJobs.TryRemove(key,out _);}
        }else throw new InvalidOperationException("Tác vụ không còn ở trạng thái này.");
        if(current!=null&&Permit())send(new{kind="threadJob",rid,job=JobView(current)});
    }
}
