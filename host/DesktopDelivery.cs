using System.Diagnostics;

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
        threadJobs?.Revoke(actor,remoteOnly);
        schedule?.Revoke(actor,remoteOnly);
        ScheduleChanged();
    }
    private void ScheduleChanged()=>Broadcast?.Invoke(new {kind="scheduleChanged"});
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
        await mutations.WaitAsync();
        try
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
        finally{mutations.Release();}
    }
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
                if(status=="ready"&&!storage.Current.Paused&&schedule.Due() is {} due)
                    await DeliverDue(due,stop);
            }
            catch(OperationCanceledException) when(stop.IsCancellationRequested){return;}
            catch(Exception){/* Never log scheduled text or forward it to other devices. */}
            try{await Task.Delay(420,stop);}catch(OperationCanceledException){return;}
        }
    }
    private async Task DeliverDue(MessageSchedule.Job waiting,CancellationToken stop)
    {
        await mutations.WaitAsync(stop);
        try
        {
            if(storage.Current.Paused||status!="ready"||stop.IsCancellationRequested)return;
            bool Permit()=>Authorized(waiting.Owner,waiting.Remote)&&MatchesProject(storage.Current,waiting);
            var job=Book.Claim(waiting,Permit());
            ScheduleChanged();
            if(job==null)return;
            bool submitted=false;
            try{
                var folder=new Folder(job.Project,"",job.Path,false);
                await CheckDesktopThread(job.Thread,folder);
                if(Json.Now-job.Due>MessageSchedule.Grace){Book.Finish(job,"expired");return;}
                if(!Permit()||storage.Current.Paused||!Book.Sending(job)||stop.IsCancellationRequested){
                    Book.Finish(job,"blocked");return;
                }
                // Persist the claim before handing the id to Codex. Only a
                // positive receipt marks it accepted. On timeout do not replay.
                var inputs=Attachment.Input(default,job.Text);
                if(active.TryGetValue(job.Thread,out var local)&&basicWriters.ContainsKey(job.Thread)){
                    submitted=true;
                    var answer=await Writer(job.Thread).Request("turn/steer",new{threadId=job.Thread,expectedTurnId=local.Turn,input=inputs,clientUserMessageId=job.Id});
                    Book.Finish(job,answer.Str("turnId")==local.Turn?"steered":"review");
                }else{
                    var turn=DesktopTurn(job.Thread);
                    submitted=true;
                    if(turn!=""){
                        bool InTime()=>Permit()&&!storage.Current.Paused&&Book.Sending(job)&&Json.Now-job.Due<=MessageSchedule.Grace;
                        var submit=steeringLane.TryRun(job.Thread,()=>AppendDesktop(job.Thread,job.Id,inputs,job.Text,turn,InTime));
                        if(submit==null)Book.Finish(job,"blocked");else _=FinishTimedSteer(job,submit);
                    }else{
                        await EnqueueDesktop(job.Thread,job.Id,inputs);
                        Book.Finish(job,"queued");
                        _=EnsureDesktopOpen(job.Thread,job.Id,job.Owner,job.Remote,false);
                    }
                }
                Broadcast?.Invoke(new {kind="changed",project=job.Project,thread=job.Thread});
            }catch(Exception){Book.Finish(job,submitted?"review":"blocked");}
            finally{ScheduleChanged();}
        }
        finally{mutations.Release();}
    }
    private async Task FinishTimedSteer(MessageSchedule.Job job,Task<string> pendingInput)
    {
        try{
            var result=await pendingInput;
            Book.Finish(job,result is "withdrawn" or "notSent"?"blocked":result);
            ScheduleChanged();
        }catch(Exception){/* On restart an unresolved claim goes to review. */}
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
            if(ReceiptTurn(history,job.Id)!="")changed|=schedule.CheckReceipt(job,"accepted");
        }
        if(changed)ScheduleChanged();
    }
    private async Task VerifySchedules()
    {
        if(schedule==null)return;
        var stop=stopQuestions.Token;
        var last=new Dictionary<string,long>();
        while(!stop.IsCancellationRequested){
            var delay=1500;
            try{
                if(status=="ready"&&!storage.Current.Paused){
                    var open=Book.View(WindowsOwner).Where(j=>j.State=="queued"||j.State=="review"&&Json.Now-j.Changed<3600000).ToArray();
                    foreach(var stale in last.Keys.Except(open.Select(j=>j.Id)).ToArray())last.Remove(stale);
                    foreach(var job in open){
                        if(stop.IsCancellationRequested)return;
                        if(!MatchesProject(storage.Current,job)||!Authorized(job.Owner,job.Remote))continue;
                        var age=Json.Now-job.Changed;
                        var fresh=age<20_000&&job.State=="queued";
                        if(fresh)delay=450;
                        if(Json.Now-last.GetValueOrDefault(job.Id)<(fresh?800:age<120_000?4000:60000))continue;
                        last[job.Id]=Json.Now;
                        var queue=await rpc.Request("thread/queue/list",new{threadId=job.Thread,limit=100},8);
                        if(queue.Values("data").Any(q=>q.Str("clientUserMessageId")==job.Id))continue;
                        if(await Receipt(job.Thread,job.Id)!=""){
                            if(Book.CheckReceipt(job,"accepted"))ScheduleChanged();
                        }else if(job.State=="queued"&&Json.Now-job.Changed>30000&&Book.CheckReceipt(job,"review"))ScheduleChanged();
                    }
                }
            }catch(Exception){}
            try{await Task.Delay(delay,stop);}catch(OperationCanceledException){return;}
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
    private async Task<string> NewDesktopChat(Folder f,string title,ModelOptions model,string effort,string tier,Func<bool> allowed)
    {
        using var seed=new CodexRpc();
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
    internal static bool ValidReceipt(JsonElement reply,string rid)=>rid!=""&&reply.Get("queuedSubmission").Str("clientUserMessageId",100)==rid&&reply.Get("queuedSubmission").Str("id")!="";
    internal sealed record QueuedView(string Client,string Text);
    internal static QueuedView[] QueuePreview(JsonElement response)=>response.Values("data").Take(24)
        .Select(q=>new QueuedView(q.Str("clientUserMessageId",90),Json.Limit(string.Join(" ",q.Values("input")
            .Where(t=>t.Str("type")=="text").Take(4).Select(t=>t.Str("text",320))),320)))
        .Where(q=>q.Client!="").ToArray();
    private async Task<QueuedView[]> QueueState(string id)
    {
        var response=await rpc.Request("thread/queue/list",new {threadId=id,limit=24},8);
        return QueuePreview(response);
    }
    private async Task EnsureDesktopOpen(string id,string rid,string actor,bool remote,bool fresh)
    {
        try{
            // A loaded Desktop session consumes the shared queue itself. Give
            // it a chance to do so without changing the user's foreground tab.
            if(!fresh)await Task.Delay(8500,stopQuestions.Token);
            if(stopQuestions.IsCancellationRequested||!Authorized(actor,remote)||storage.Current.Paused)return;
            if(!fresh&&!(await QueueState(id)).Any(q=>q.Client==rid))return;
            if(!Guid.TryParseExact(id,"D",out var thread))return;
            if(!fresh&&!DesktopSteering.CanReveal())return;
            Process.Start(new ProcessStartInfo("codex://threads/"+thread.ToString("D")){UseShellExecute=true});
        }
        catch(Exception){/* Receipt already exists. Never send the same prompt twice. */}
    }
}
