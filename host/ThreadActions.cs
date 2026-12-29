namespace UmiLink;

internal sealed partial class CodexEngine
{
    internal const int MaxThreads=50;
    internal sealed record ThreadChoice(string Thread,string Project,long Updated,bool Archived);
    internal sealed record ThreadOutcome(string Thread,string Project,string Error="");
    private int managing;
    internal static (string Action,ThreadChoice[] Choices) ReadChoices(JsonElement packet)
    {
        const string invalid="Danh sách hội thoại không hợp lệ. Hãy chọn lại.";
        string action=packet.Str("action",24);
        var list=packet.Get("items");
        if(action is not ("archive" or "unarchive" or "delete")||!Guid.TryParseExact(packet.Str("rid",80),"D",out _)||
            list.ValueKind!=JsonValueKind.Array||list.GetArrayLength() is <1 or >MaxThreads)
            throw new InvalidOperationException(invalid);
        if(action=="delete"&&(!packet.Is("confirmed")||packet.Num("count")!=list.GetArrayLength()))
            throw new InvalidOperationException("Hãy xác nhận số hội thoại cần xóa.");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var choices=list.EnumerateArray().Select(item=>{
            var id=item.Str("thread",110);var project=item.Str("project",80);var updated=item.Num("updated");
            bool archived=item.Is("archived");
            if(!Guid.TryParseExact(id,"D",out _)||id.Length!=36||project.Length is <1 or >40||!seen.Add(id)||
                updated<=0||item.Get("archived").ValueKind is not (JsonValueKind.False or JsonValueKind.True)||
                action=="archive"&&archived||action=="unarchive"&&!archived)throw new InvalidOperationException(invalid);
            return new ThreadChoice(id.ToLowerInvariant(),project,updated,archived);
        }).ToArray();
        return(action,choices);
    }
    internal static bool SameTarget(ThreadChoice row,JsonElement thread,Folder folder,string home)
    {
        if(row.Project!=folder.Id||thread.Str("id")!=row.Thread||thread.Is("ephemeral")||
            thread.Str("attachedToThreadId")!=""||!SameFolder(thread.Str("cwd",4096),folder)||
            thread.Num("updatedAt")*1000!=row.Updated)return false;
        var path=ActivityView.SessionFile(home,row.Thread,thread.Str("path",4096));
        var root=Path.Combine(home,row.Archived?"archived_sessions":"sessions")+Path.DirectorySeparatorChar;
        return path!=null&&path.StartsWith(root,StringComparison.OrdinalIgnoreCase);
    }
    private bool Unfinished(string thread)=>basicWriters.ContainsKey(thread)||active.ContainsKey(thread)||
        pending.Values.Any(q=>q.Thread==thread)||desktopCard?.Thread==thread||steeringLane.Busy(thread)||modeLocks.ContainsKey(thread);

    private void CompleteChange(string action,string id)
    {
        sessionFiles.TryRemove(id,out _);
        historyFeed.ForgetThread(id);
        if(action!="delete")return;
        scopes.TryRemove(id,out _);choices.TryRemove(id,out _);threadTitles.TryRemove(id,out _);
        try{if(Own(id))storage.Change(p=>p with{Own=p.Own.Where(t=>t!=id).ToArray()});}catch(Exception){/* Codex already acknowledged the change. */}
        try{if(schedule?.ForgetFinished(id)==true)ScheduleChanged();}catch(Exception){/* This cannot undo a confirmed deletion. */}
    }
    private async Task<string> ChangeThread(string action,ThreadChoice choice,Func<bool> permit,
        CodexRpc client,Func<bool> claim,Action<string>? changed=null)
    {
        string id=choice.Thread;
        bool dispatched=false;
        var folder=Projects().FirstOrDefault(f=>f.Id==choice.Project);
        if(folder==null||!permit()||scopes.GetValueOrDefault(id)!=choice.Project)return "denied";
        if(Unfinished(id))return "busy";
        if(schedule==null||schedule.HasPending(id))return "schedule";
        var native=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var expected=ThreadVerification.EventFor(action);
        void Notice(string method,JsonElement data,JsonElement request){
            if(method==expected&&data.Str("threadId")==id&&request.ValueKind==JsonValueKind.Undefined)native.TrySetResult();
        }
        try{
            var thread=(await client.Request("thread/read",new{threadId=id,includeTurns=false},15)).Get("thread");
            if(!SameTarget(choice,thread,folder,DesktopLibrary.Home))return "stale";
            TrackFile(thread);
            if(thread.Get("status").Str("type")=="active"||!choice.Archived&&DesktopTurn(id)!="")return "busy";
            if(!choice.Archived){
                var queue=await client.Request("thread/queue/list",new{threadId=id,limit=1},10);
                if(queue.Get("data").ValueKind!=JsonValueKind.Array||queue.Values("data").Any())return "busy";
            }
            var turns=await client.Request("thread/turns/list",new{threadId=id,limit=1,sortDirection="desc",itemsView="notLoaded"},15);
            if(turns.Get("data").ValueKind!=JsonValueKind.Array||turns.Values("data").Any(t=>t.Str("status")=="inProgress")||Unfinished(id))return "busy";
            if(!choice.Archived&&DesktopTurn(id)!="")return "busy";
            if(schedule.HasPending(id))return "schedule";
            if(!permit()||!Projects().Contains(folder)||scopes.GetValueOrDefault(id)!=folder.Id)return "denied";
            // Mark the in-flight item before issuing the one and only mutation.
            // Never replay it on timeout, permission loss, or process restart.
            string method=action switch{"archive"=>"thread/archive","unarchive"=>"thread/unarchive","delete"=>"thread/delete",_=>throw new InvalidDataException()};
            if(!claim()||!permit())return "denied";
            client.Event+=Notice;
            dispatched=true;
            var ack=client.Request(method,new{threadId=id},45);
            if(await Task.WhenAny(ack,native.Task)==ack)await ack;
            else _=ack.ContinueWith(t=>_ = t.Exception,TaskContinuationOptions.OnlyOnFaulted);
        }
        catch(Exception ex){
            if(!dispatched)return ThreadVerification.Missing(ex,id)?"missing":ThreadVerification.Classify(ex,false);
            if(!native.Task.IsCompletedSuccessfully){
                string result=ThreadVerification.Classify(ex,true);
                if(result!="verify")return result;
                changed?.Invoke("checking");
                if(!permit())return "verify";
                try{
                    if(!await ThreadVerification.Check(client,action,id,folder)&&!native.Task.IsCompletedSuccessfully)return "verify";
                }catch(Exception){if(!native.Task.IsCompletedSuccessfully)return "verify";}
            }
        }
        finally{client.Event-=Notice;}
        CompleteChange(action,id);
        return "";
    }
    private async Task Manage(JsonElement p,string actor,bool remote,Func<bool> allowed,Action<object> send)
    {
        var (action,items)=ReadChoices(p);
        string rid=p.Str("rid",80);
        int version=Volatile.Read(ref revision);
        bool Permit()=>allowed()&&!storage.Current.Paused&&status=="ready"&&version==Volatile.Read(ref revision)&&Authorized(actor,remote);
        if(!Permit())throw PermissionRequired();
        if(p.Is("background")){
            StartThreadBatch(actor,rid,action,items,remote,p.Is("alert"),version,Permit,send);
            return;
        }
        // Older phones did not consent to a detached operation. Preserve their
        // connection-scoped behaviour and original response format.
        if(Interlocked.CompareExchange(ref managing,1,0)!=0)throw new InvalidOperationException("PC đang xử lý một danh sách khác. Hãy chờ kết quả.");
        var done=new List<ThreadOutcome>();
        try{
            if(ThreadBatchBusy)throw new InvalidOperationException("PC đang xử lý tác vụ nền.");
            var token="manage:"+rid;
            if(sends.Count>2048)foreach(var item in sends.Where(x=>x.Value<Json.Now-3600000))sends.TryRemove(item.Key,out _);
            if(!sends.TryAdd(token,Json.Now))throw new InvalidOperationException("Yêu cầu đã được xử lý. Hãy làm mới danh sách.");
            foreach(var item in items){
                if(!Permit())break;
                string error;
                await mutations.WaitAsync();
                try{error=ThreadVerification.Message(await ChangeThread(action,item,Permit,rpc,()=>true));}
                finally{mutations.Release();}
                done.Add(new(item.Thread,item.Project,error));
                if(error=="")Broadcast?.Invoke(new{kind="threadChanged",action,thread=item.Thread,project=item.Project});
                if(allowed()&&items.Length>1)send(new{kind="threadProgress",rid,finished=done.Count,total=items.Length});
            }
            foreach(var item in items.Skip(done.Count))done.Add(new(item.Thread,item.Project,"Đã dừng vì kết nối hoặc quyền truy cập thay đổi."));
            if(allowed())send(new{kind="threadResult",rid,action,results=done});
        }finally{Volatile.Write(ref managing,0);}
    }
}
