namespace UmiLink;

internal sealed partial class CodexEngine
{
    // Only Shell supplies this identifier. Wire peers are authenticated device
    // fingerprints; no field from user JSON is used to select an identity.
    internal const string WindowsOwner="local-windows";
    private readonly MessageSchedule? schedule=OpenBook(storage.Dir);
    private static MessageSchedule? OpenBook(string folder)
    {
        try{return new MessageSchedule(folder);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException or JsonException or InvalidDataException){return null;}
    }
    internal static bool CanUseDesktop(Prefs prefs,string owner,bool remote=false)
        =>owner==WindowsOwner?!remote:prefs.Paired.Any(d=>d.Kid==owner&&d.DesktopChat&&
            (!remote||prefs.Internet&&d.Internet&&d.Provisioned));
    private bool Authorized(string actor,bool remote)=>CanUseDesktop(storage.Current,actor,remote);
    private static InvalidOperationException PermissionRequired()=>new("Trên PC, vào Thiết bị và bật Toàn quyền Codex cho điện thoại này.");
    internal static bool MatchesProject(Prefs prefs,MessageSchedule.Job job)
    {
        var match=prefs.Folders.FirstOrDefault(f=>string.Equals(Normalize(f.Path),Normalize(job.Path),StringComparison.OrdinalIgnoreCase));
        return match!=null?match.Id==job.Project:prefs.Library&&IsLocal(job.Path)&&DesktopLibrary.FolderId(Normalize(job.Path))==job.Project;
    }
    private void RestrictSchedules()
    {
        var prefs=storage.Current;
        schedule?.Restrict(job=>MatchesProject(prefs,job));
        ScheduleChanged();
    }
    public void RevokeScheduled(string actor,bool remoteOnly=false)
    {
        choiceConfirmation.Revoke(actor);
        receipts.Revoke(actor,remoteOnly);
        trackedInputs.Revoke(actor,remoteOnly);
        threadJobs?.Revoke(actor,remoteOnly);
        schedule?.Revoke(actor,remoteOnly);
        ScheduleChanged();
    }
    private readonly SemaphoreSlim scheduleChanged=new(0,1);
    private void ScheduleChanged()
    {
        try{scheduleChanged.Release();}catch(SemaphoreFullException){}
        Broadcast?.Invoke(new {kind="scheduleChanged"});
    }
    private MessageSchedule Book=>schedule??throw new InvalidOperationException("Không đọc được lịch hẹn trên máy tính. Hãy mở lại Umi Link trên PC.");
    private void ScheduleView(string actor,string rid,Action<object> send,string saved="")
    {
        var prefs=storage.Current;
        var snapshot=Book.Snapshot(actor);
        var rows=snapshot.Rows.Where(j=>MatchesProject(prefs,j))
            .Select(j=>new {j.Id,j.Project,j.Thread,j.Due,j.Revision,j.State,j.Changed,j.Sent,
                title=threadTitles.GetValueOrDefault(j.Thread,"Hội thoại trên PC"),preview=Json.Limit(j.Text,120)});
        var confirmed=snapshot.Confirmed.Select(r=>new {r.Id,r.State,r.Due,r.Changed}).ToArray();
        send(new {kind="scheduled",rid,saved,now=Json.Now,rows=rows.ToArray(),confirmed});
    }
    private async Task ScheduleCommand(JsonElement p,string actor,bool remote,string rid,Func<bool> allowed,Action<object> send)
    {
        if(!Authorized(actor,remote))throw PermissionRequired();
        var action=p.Str("action",18);
        string key=p.Str("job",64),version=p.Str("revision",64);
        if(action=="list"){ScheduleView(actor,rid,send);return;}
        if(action=="detail"){
            var row=Book.View(actor).FirstOrDefault(j=>j.Id==key&&j.Revision==version&&MatchesProject(storage.Current,j))
                ??throw new InvalidOperationException("Tin hẹn không còn trong danh sách.");
            if(allowed()&&Authorized(actor,remote))send(new {kind="scheduledDetail",rid,row.Id,row.Revision,row.Text,row.Thread,row.Project});
            return;
        }
        using(await mutations.Enter())
        {
            if(!allowed()||!Authorized(actor,remote))return;
            // The local PC may manage phone timers. Recover the authenticated
            // owner and the network restriction from the persisted job only.
            var target=key==""?null:Book.View(actor).FirstOrDefault(j=>j.Id==key&&j.Revision==version&&MatchesProject(storage.Current,j))
                ??throw new InvalidOperationException("Tin hẹn đã thay đổi. Hãy kiểm tra lại danh sách.");
            var owner=target?.Owner??actor;
            var needsInternet=remote||target?.Remote==true;
            if(action=="cancel"){
                Book.Cancel(owner,key,version);
                ScheduleView(actor,rid,send,key);ScheduleChanged();return;
            }
            if(action!="save"||p.Get("image").ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null))
                throw new InvalidOperationException("Hẹn gửi chỉ hỗ trợ tin văn bản.");
            var f=Project(p.Str("project",40));
            var thread=p.Str("thread",110);var text=p.Str("text",MessageSchedule.TextLimit+1);
            if(text.Length>MessageSchedule.TextLimit)throw new InvalidOperationException("Tin hẹn gửi dài tối đa 12.000 ký tự.");
            if(changingThreads.ContainsKey(thread))throw new InvalidOperationException("PC đang cập nhật hội thoại này.");
            await CheckDesktopThread(thread,f);
            if(!allowed()||!Authorized(actor,remote))return;
            if(!Authorized(owner,needsInternet))throw PermissionRequired();
            var job=Book.Store(owner,f,thread,text,p.Num("due"),rid,needsInternet,key,version);
            if(!Authorized(owner,needsInternet)){Book.Revoke(owner,needsInternet);throw PermissionRequired();}
            ScheduleView(actor,rid,send,job.Id);ScheduleChanged();
        }
    }
    private readonly ScheduleLanes timedInputs=new(8),receiptChecks=new(8),wakeups=new(MessageSchedule.Limit);
    private readonly SemaphoreSlim checkQueue=new(0,1);
    private int recheckAfterReply;
    private void QuestionClosed()
    {
        choiceConfirmation.Clear();
        Interlocked.Exchange(ref recheckAfterReply,1);
        SignalQueue();
    }
    private bool CanDeliver(MessageSchedule.Job job)=>status=="ready"&&!stopQuestions.IsCancellationRequested&&
        !storage.Current.Paused&&Authorized(job.Owner,job.Remote)&&MatchesProject(storage.Current,job)&&
        !changingThreads.ContainsKey(job.Thread);
    private async Task WatchSchedule()
    {
        if(schedule==null)return;
        var stop=stopQuestions.Token;
        long lastClean=0;
        while(!stop.IsCancellationRequested)
        {
            try{
                if(Json.Now-lastClean>3600_000){schedule.Prune();lastClean=Json.Now;}
                if(schedule.ExpireOverdue())ScheduleChanged();
                if(status=="ready"&&!storage.Current.Paused)
                    foreach(var due in schedule.Ready())
                        if(!changingThreads.ContainsKey(due.Thread))timedInputs.TryRun(due.Thread,()=>DeliverReady(due,stop));
            }
            catch(OperationCanceledException) when(stop.IsCancellationRequested){return;}
            catch(Exception){/* Never log scheduled text or forward it to other devices. */}
            try{await scheduleChanged.WaitAsync(schedule.NextCheck(),stop);}catch(OperationCanceledException){return;}
        }
    }
    private async Task DeliverReady(MessageSchedule.Job? job,CancellationToken stop)
    {
        while(job!=null&&!stop.IsCancellationRequested&&status=="ready"&&!storage.Current.Paused){
            string id=job.Thread;
            if(changingThreads.ContainsKey(id))return;
            await DeliverDue(job,stop);
            job=Book.Ready().FirstOrDefault(j=>j.Thread==id);
        }
    }
    private async Task DeliverDue(MessageSchedule.Job waiting,CancellationToken stop)
    {
        // The ledger makes the claim atomic with edits and cancellation. No
        // slow RPC or desktop action can hold up another chat's deadline.
        if(stop.IsCancellationRequested||storage.Current.Paused||status!="ready")return;
        var job=Book.Claim(waiting,CanDeliver(waiting));
        ScheduleChanged();
        if(job==null)return;
        bool submitted=false;
        try{
            await CheckDesktopThread(job.Thread,new Folder(job.Project,"",job.Path,false));
            var inputs=Attachment.Input(default,job.Text);
            var turn=DesktopTurn(job.Thread);
            if(Json.Now-job.Due>MessageSchedule.Grace){Book.Finish(job,"expired");return;}
            if(!CanDeliver(job)||!Book.Sending(job)){Book.Finish(job,"blocked");return;}
            if(active.TryGetValue(job.Thread,out var local)&&localWriters.TryGetValue(job.Thread,out var writer)){
                submitted=true;
                var answer=await writer.Rpc.Request("turn/steer",new{threadId=job.Thread,expectedTurnId=local.Turn,input=inputs,clientUserMessageId=job.Id});
                Book.Finish(job,answer.Str("turnId")==local.Turn?"steered":"review");
            }else{
                submitted=true;
                var queuedId=await EnqueueTimer(job,inputs);
                Book.Finish(job,"queued",queuedId,turn);
                if(Book.View(WindowsOwner).FirstOrDefault(j=>j.Id==job.Id&&j.QueueId==queuedId&&j.State=="queued") is {} row)
                    trackedInputs.Track(row,inputs,true,Volatile.Read(ref revision),turn!="");
                SignalQueue();
            }
            Broadcast?.Invoke(new {kind="changed",project=job.Project,thread=job.Thread});
        }catch(Exception){Book.Finish(job,submitted?"review":"blocked");}
        finally{ScheduleChanged();}
    }
    private async Task<string> EnqueueTimer(MessageSchedule.Job job,object[] inputs)
    {
        try{return await EnqueueDesktop(job.Thread,job.Id,inputs);}
        catch(Exception){
            // A lost reply is not permission to add a second copy. Recover
            // only a single matching text submission from the original chat.
            if(!CanDeliver(job)||!Book.Sending(job))throw;
            var queue=await rpc.Request("thread/queue/list",new{threadId=job.Thread,limit=100},8);
            var recovered=RecoverTimerId(queue,job);
            if(recovered=="")throw;
            return recovered;
        }
    }
    internal static string RecoverTimerId(JsonElement queue,MessageSchedule.Job job)
    {
        if(job.State!="sending"||job.Text==""||queue.Get("nextCursor").ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined))return "";
        var matches=queue.Values("data").Where(q=>q.Str("clientUserMessageId")==job.Id).Take(2).ToArray();
        if(matches.Length!=1)return "";
        var inputs=matches[0].Values("input").Take(2).ToArray();
        string key=matches[0].Str("id",161);
        return key.Length<=160&&inputs.Length==1&&inputs[0].Str("type")=="text"&&
            inputs[0].Str("text",MessageSchedule.TextLimit+1)==job.Text?key:"";
    }
    // A chat read can confirm a pending delivery before the background poll.
    // Only a user item in that exact thread with the original client ID counts.
    private void ConfirmFromHistory(string thread,JsonElement history)
    {
        if(schedule==null||!schedule.HasUnconfirmed(thread))return;
        var changed=false;
        foreach(var job in schedule.View(WindowsOwner)){
            if(job.Thread!=thread||job.State is not ("queued" or "review")||
               !MatchesProject(storage.Current,job)||!Authorized(job.Owner,job.Remote))continue;
            var turn=ReceiptTurn(history,job.Id);
            if(turn!="")changed|=schedule.CheckReceipt(job,turn==job.ExpectedTurn?"steered":"accepted");
        }
        if(changed)ScheduleChanged();
    }
    private async Task VerifySchedules()
    {
        var stop=stopQuestions.Token;
        var last=new Dictionary<string,long>();
        while(!stop.IsCancellationRequested){
            var delay=1500;
            try{
                if(status=="ready"&&!storage.Current.Paused){
                    var open=QueuedWork();
                    if(Interlocked.Exchange(ref recheckAfterReply,0)!=0)
                        foreach(var key in open.Select(j=>j.Thread).Distinct()){
                            last.Remove(key);
                            if(DesktopTurn(key)=="")nextWake.TryRemove(key,out _);
                        }
                    foreach(var stale in last.Keys.Except(open.Select(j=>j.Thread)).ToArray()){
                        last.Remove(stale);nextWake.TryRemove(stale,out _);
                    }
                    foreach(var group in open.GroupBy(j=>j.Thread)){
                        if(stop.IsCancellationRequested)return;
                        var jobs=group.Where(CanDeliver).ToArray();
                        if(jobs.Length==0)continue;
                        var age=Json.Now-jobs.Max(j=>j.Changed);
                        var fresh=age<20_000&&jobs.Any(j=>j.State=="queued");
                        if(fresh)delay=300;
                        if(Json.Now-last.GetValueOrDefault(group.Key)<(fresh?600:age<120_000?4000:30000))continue;
                        if(receiptChecks.TryRun(group.Key,()=>VerifyThread(group.Key,jobs)))last[group.Key]=Json.Now;
                    }
                }
            }catch(Exception){}
            try{await checkQueue.WaitAsync(delay,stop);}catch(OperationCanceledException){return;}
        }
    }
    private async Task VerifyThread(string id,MessageSchedule.Job[] jobs)
    {
        var queue=await rpc.Request("thread/queue/list",new{threadId=id,limit=100},8);
        if(queue.Get("data").ValueKind!=JsonValueKind.Array)return;
        var left=queue.Values("data").Select(q=>q.Str("clientUserMessageId")).ToHashSet();
        var complete=queue.Get("nextCursor").ValueKind is JsonValueKind.Null or JsonValueKind.Undefined;
        var absent=new List<MessageSchedule.Job>();
        foreach(var job in jobs.Where(j=>!left.Contains(j.Id))){
            if(trackedInputs.Find(job.Id) is {Timer:false} manual&&manual.Row==job){
                if(complete){
                    if(left.Count==0)await RevealConsumed(manual);
                    trackedInputs.Forget(manual);Broadcast?.Invoke(new{kind="changed",thread=id,project=job.Project});
                }
            }else if(schedule?.HasUnconfirmed(id)==true)absent.Add(job);
        }
        if(absent.Count!=0){
            var history=await rpc.Request("thread/turns/list",new{threadId=id,limit=Math.Max(4,jobs.Length),itemsView="full",sortDirection="desc"},12);
            ConfirmFromHistory(id,history);
            if(queue.Get("nextCursor").ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                foreach(var job in absent)
                    if(job.State=="queued"&&Json.Now-job.Changed>30000&&CanDeliver(job)&&Book.CheckReceipt(job,"review"))ScheduleChanged();
        }
        if(left.Count!=0&&complete){
            TrySteerHead(id,queue);
            TryWakeScheduled(id,queue);
        }
    }
    internal static bool DesktopTarget(JsonElement thread,string id,Folder f,string home)
    {
        if(!Guid.TryParseExact(id,"D",out _)||thread.Str("id")!=id||thread.Is("ephemeral")||
           thread.Str("attachedToThreadId")!=""||!SameFolder(thread.Str("cwd",4096),f))return false;
        var path=ActivityView.SessionFile(home,id,thread.Str("path",4096));
        return path!=null&&path.StartsWith(Path.Combine(home,"sessions")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    }
    private async Task CheckDesktopThread(string id,Folder f)
    {
        if(!Guid.TryParseExact(id,"D",out _)||!Directory.Exists(f.Path))throw new InvalidOperationException("Không tìm thấy hội thoại hoặc thư mục trên PC.");
        var thread=(await rpc.Request("thread/read",new {threadId=id,includeTurns=false},12)).Get("thread");
        if(!DesktopTarget(thread,id,f,DesktopLibrary.Home))
            throw new InvalidOperationException("Hội thoại đã lưu trữ hoặc không còn trong dự án này.");
        TrackFile(thread);scopes[id]=f.Id;
    }
    // A short-lived creator saves just the name. It must release its writer
    // before the first prompt is queued for the official Desktop client.
    private readonly SemaphoreSlim newWriters=new(2,2);
    private async Task<string> NewDesktopChat(Folder f,string title,ModelOptions model,string effort,string tier,Func<bool> allowed)
    {
        await newWriters.WaitAsync(stopQuestions.Token);
        try{
            if(!allowed())throw PermissionRequired();
            return await SeedDesktopChat(f,title,model,effort,tier,allowed);
        }finally{newWriters.Release();}
    }
    private async Task<string> SeedDesktopChat(Folder f,string title,ModelOptions model,string effort,string tier,Func<bool> allowed)
    {
        await using var seed=new CodexRpc();
        await seed.Start(storage.Dir);
        if(!allowed())throw PermissionRequired();
        var args=new Dictionary<string,object?> {["cwd"]=f.Path,["sandbox"]="danger-full-access",["approvalPolicy"]="never",["approvalsReviewer"]="user"};
        model.Apply(args,effort,tier,false);
        var created=await seed.Request("thread/start",args,16);
        var t=created.Get("thread");var id=t.Str("id",110);
        if(!Guid.TryParseExact(id,"D",out _)||!SameFolder(t.Str("cwd",4096),f)||t.Str("forkedFromId")!=""||!allowed())
            throw new InvalidOperationException("Không mở được hội thoại mới trên PC.");
        await seed.Request("thread/name/set",new {threadId=id,name=title},10);
        return id;
    }
    private async Task<string> EnqueueDesktop(string id,string rid,object[] input)
    {
        try{
            var added=await rpc.Request("thread/queue/add",new {threadId=id,clientUserMessageId=rid,input},15);
            if(!ValidReceipt(added,rid))throw new IOException("Chưa xác nhận được tin gửi. Hãy kiểm tra hàng đợi của Codex PC.");
            return added.Get("queuedSubmission").Str("id",160);
        }
        catch(InvalidOperationException e) when(e.Message.Contains("method",StringComparison.OrdinalIgnoreCase)||e.Message.Contains("experimental",StringComparison.OrdinalIgnoreCase))
        {throw new InvalidOperationException("Hãy cập nhật Codex trên PC để dùng chung cuộc trò chuyện.");}
    }
    // An interrupted queue/add may already have committed. Look up the exact
    // submission once. Never retry the write or match on preview text alone.
    private async Task<string> SubmitManual(string id,string rid,object[] input,Func<bool> allowed)
    {
        try{return await EnqueueDesktop(id,rid,input);}
        catch(Exception e)when(e is IOException or TimeoutException){
            if(!allowed())throw;
            try{
                var snapshot=await rpc.Request("thread/queue/list",new{threadId=id,limit=100},5);
                if(!allowed())throw PermissionRequired();
                var key=QueuedInputs.Recover(snapshot,rid,input);
                if(key!="")return key;
                if(await Receipt(id,rid)!=""&&allowed())return ""; // Already consumed.
            }catch(Exception){/* Keep the original result uncertain. */}
            throw new IOException("Chưa xác nhận được tin gửi. Hãy kiểm tra chat và hàng đợi trước khi gửi lại.");
        }
    }
    internal static bool ValidReceipt(JsonElement reply,string rid)=>rid!=""&&reply.Get("queuedSubmission").Str("clientUserMessageId",100)==rid&&reply.Get("queuedSubmission").Str("id")!="";
    internal sealed record QueuedView(string Client,string Text,bool CanSteer=false);
    internal static QueuedView[] QueuePreview(JsonElement response)=>response.Values("data").Take(24)
        .Select(q=>new QueuedView(q.Str("clientUserMessageId",90),Json.Limit(string.Join(" ",q.Values("input")
            .Where(t=>t.Str("type")=="text").Take(4).Select(t=>t.Str("text",320))),320)))
        .Where(q=>q.Client!="").ToArray();
    private async Task<QueuedView[]> QueueState(string id,string actor="")
    {
        var response=await rpc.Request("thread/queue/list",new {threadId=id,limit=24},8);
        var rows=QueuePreview(response);
        if(actor!=""&&rows.Length!=0&&trackedInputs.Find(rows[0].Client) is {CanSteer:true} entry&&
            entry.Row.Owner==actor&&entry.Row.Thread==id&&OriginalTurn(entry,threadTitles.GetValueOrDefault(id,""))&&
            LiveHead(id,response)==entry.Row)rows[0]=rows[0] with {CanSteer=true};
        return rows;
    }
}
