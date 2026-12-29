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
            return new ThreadChoice(id,project,updated,archived);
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
        pending.Values.Any(q=>q.Thread==thread)||desktopCard?.Thread==thread||steeringLane.Busy(thread);

    private async Task<string> ChangeThread(string action,ThreadChoice choice,Func<bool> permit)
    {
        const string stale="Hội thoại đã thay đổi. Hãy làm mới danh sách.";
        const string busy="Đang xử lý hoặc có tin chờ gửi.";
        const string missing="Không còn quyền quản lý hội thoại này.";
        var id=choice.Thread;
        if(!permit()||!scopes.TryGetValue(id,out var known)||known!=choice.Project)return missing;
        var folder=Projects().FirstOrDefault(f=>f.Id==choice.Project);
        if(folder==null)return missing;
        if(Unfinished(id))return busy;
        if(schedule==null||schedule.HasPending(id))return "Cần kiểm tra hoặc hủy tin đã hẹn trước.";
        var thread=(await rpc.Request("thread/read",new{threadId=id,includeTurns=false},10)).Get("thread");
        if(!SameTarget(choice,thread,folder,DesktopLibrary.Home))return stale;
        TrackFile(thread);
        if(thread.Get("status").Str("type")=="active"||!choice.Archived&&DesktopTurn(id)!="")return busy;
        if(!choice.Archived){
            var queue=await rpc.Request("thread/queue/list",new{threadId=id,limit=1},8);
            if(queue.Get("data").ValueKind!=JsonValueKind.Array||queue.Values("data").Any())return busy;
        }
        var turns=await rpc.Request("thread/turns/list",new{threadId=id,limit=1,sortDirection="desc",itemsView="notLoaded"},10);
        if(turns.Get("data").ValueKind!=JsonValueKind.Array||turns.Values("data").Any(t=>t.Str("status")=="inProgress")||Unfinished(id))return busy;
        if(!choice.Archived&&DesktopTurn(id)!="")return busy;
        if(!permit()||!Projects().Contains(folder)||scopes.GetValueOrDefault(id)!=folder.Id)return missing;
        // Use Codex's native operations only. No direct moves, SQLite edits or
        // filesystem deletion. A failure is never retried as a different action.
        string method=action switch{"archive"=>"thread/archive","unarchive"=>"thread/unarchive","delete"=>"thread/delete",_=>throw new InvalidDataException()};
        await rpc.Request(method,new{threadId=id},18);
        sessionFiles.TryRemove(id,out _);
        historyFeed.Reset();
        if(action=="delete"){
            scopes.TryRemove(id,out _);choices.TryRemove(id,out _);threadTitles.TryRemove(id,out _);
            try{if(Own(id))storage.Change(p=>p with{Own=p.Own.Where(t=>t!=id).ToArray()});}catch(IOException){}
            try{if(schedule.ForgetFinished(id))ScheduleChanged();}catch(IOException){}
        }
        return "";
    }
    private async Task Manage(JsonElement p,string actor,bool remote,Func<bool> allowed,Action<object> send)
    {
        var (action,items)=ReadChoices(p);
        string rid=p.Str("rid",80);
        int version=Volatile.Read(ref revision);
        bool Permit()=>allowed()&&!storage.Current.Paused&&status=="ready"&&version==Volatile.Read(ref revision)&&Authorized(actor,remote);
        if(!Permit())throw PermissionRequired();
        if(Interlocked.Exchange(ref managing,1)!=0)throw new InvalidOperationException("PC đang xử lý một danh sách khác. Hãy chờ kết quả.");
        var done=new List<ThreadOutcome>();
        try{
            var token="manage:"+rid;
            if(sends.Count>2048)foreach(var item in sends.Where(x=>x.Value<Json.Now-3600000))sends.TryRemove(item.Key,out _);
            if(!sends.TryAdd(token,Json.Now))throw new InvalidOperationException("Yêu cầu đã được xử lý. Hãy làm mới danh sách.");
            foreach(var item in items){
                if(!Permit())break;
                string error;
                await mutations.WaitAsync();
                try{error=await ChangeThread(action,item,Permit);}
                catch(TimeoutException){error="Chưa xác nhận được kết quả. Hãy kiểm tra lại trên PC.";}
                catch(Exception){error="Codex chưa thể xử lý. Hãy kiểm tra hội thoại trên PC.";}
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
