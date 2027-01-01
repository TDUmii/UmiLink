using System.Text.RegularExpressions;

namespace UmiLink;

internal sealed partial class CodexEngine
{
    // Fork only up to a completed turn. Another writer's in-progress turn
    // may be exposed as interrupted by a read-only app-server connection.
    internal static string ParallelAnchor(JsonElement turns,string busy)
    {
        if(turns.Get("data").ValueKind!=JsonValueKind.Array)throw new InvalidOperationException("Chưa đọc được lịch sử chat gốc.");
        foreach(var row in turns.Values("data")){
            string id=row.Str("id",110);
            if(row.Str("status")=="completed"&&id!=""&&id!=busy)return id;
        }
        return "";
    }
    private async Task StartParallel(JsonElement p,Folder folder,string source,string rid,string text,object[] input,
        string actor,bool remote,Func<bool> allowed,Action<object> send)
    {
        var stop=stopQuestions.Token;
        var project=folder.Id;
        var modelId=p.Str("model",100);
        var model=modelId!=""?models.FirstOrDefault(m=>m.Id==modelId):models.FirstOrDefault(m=>m.Default)??models.FirstOrDefault();
        if(model==null)throw new InvalidOperationException("Chọn lại mô hình cho chat song song.");
        var (effort,tier)=model.Resolve(p);
        var title=Json.Limit(Regex.Replace(text,@"\s+"," "),84);
        await newWriters.WaitAsync(stop);
        var writer=new CodexRpc();
        string id="";
        bool started=false,registered=false;
        try{
            if(!allowed())throw PermissionRequired();
            if(localWriters.Count>=MessageSchedule.Limit)throw new InvalidOperationException("PC đang chạy nhiều chat. Hãy thử lại khi một lượt kết thúc.");
            string busy=active.GetValueOrDefault(source)?.Turn??DesktopTurn(source);
            var recent=await rpc.Request("thread/turns/list",new{threadId=source,limit=20,sortDirection="desc",itemsView="summary"},10);
            var anchor=ParallelAnchor(recent,busy);
            bool inherited=anchor!="";
            await writer.Start(storage.Dir);
            await CheckDesktopThread(source,folder);
            if(!allowed()||stop.IsCancellationRequested)throw PermissionRequired();
            // Do not accept a caller-specified parent path, policy, anchor or
            // fork ID. The native Desktop provider sets the new session policy.
            var args=new Dictionary<string,object?> {["cwd"]=folder.Path,["excludeTurns"]=true};
            if(inherited){args["threadId"]=source;args["lastTurnId"]=anchor;}
            if(Own(source)){
                args["sandbox"]=folder.Write?"workspace-write":"read-only";
                args["approvalPolicy"]="on-request";args["approvalsReviewer"]="user";
            }
            model.Apply(args,effort,tier,false,true);
            var result=await writer.Request(inherited?"thread/fork":"thread/start",args,24);
            var thread=result.Get("thread");
            id=thread.Str("id",110);
            if(!Guid.TryParseExact(id,"D",out _)||id==source||thread.Str("forkedFromId")!=(inherited?source:"")||
                !SameFolder(thread.Str("cwd",4096),folder)||thread.Is("ephemeral")||thread.Str("attachedToThreadId")!=""||
                Own(source)&&result.Get("sandbox").Str("type")!=(folder.Write?"workspaceWrite":"readOnly"))
                throw new InvalidOperationException("Không xác minh được chat song song. Tin chưa được gửi.");
            if(!allowed()||stop.IsCancellationRequested)throw PermissionRequired();
            await writer.Request("thread/name/set",new{threadId=id,name=title},10);
            await CheckDesktopThread(id,folder);
            if(!allowed()||stop.IsCancellationRequested)throw PermissionRequired();
            if(DesktopFirst&&!p.Is("background")){
                // The fork is just a seed. Release it before Desktop opens the
                // child, and queue exactly once using the original receipt ID.
                await writer.DisposeAsync();
                if(!allowed()||stop.IsCancellationRequested)throw PermissionRequired();
                var key=await SubmitManual(id,rid,input,allowed);
                if(key!=""&&Authorized(actor,remote)&&Projects().Contains(folder))
                    TrackDirect(id,rid,folder,actor,remote,key,"",input,false,true);
                send(new{kind="accepted",rid,project,thread=id,desktop=true,parallel=true,inherited,queued=key!=""});
                Broadcast?.Invoke(new{kind="changed",project,thread=id});
                return;
            }
            writer.Event+=(method,data,request)=>{
                if(!localWriters.TryGetValue(id,out var bound)||bound.Rpc!=writer||data.Str("threadId")!=id){
                    if(request.ValueKind!=JsonValueKind.Undefined)_=writer.Deny(request.Clone());
                    return;
                }
                try{OnEvent(writer,method,data,request);}
                finally{if(method=="turn/completed")_=RetireWriter(id,writer,false);}
            };
            writer.Disconnected+=()=>{if(registered)_=RetireWriter(id,writer,true);};
            if(!localWriters.TryAdd(id,new(writer,Scheduled:true)))throw new InvalidOperationException("Chat song song đã có lượt chạy.");
            registered=true;
            var turnRequest=new Dictionary<string,object?> {["threadId"]=id,["input"]=input,["clientUserMessageId"]=rid};
            model.Apply(turnRequest,effort,tier,true);
            if(!allowed()||stop.IsCancellationRequested)throw PermissionRequired();
            var begin=await writer.Request("turn/start",turnRequest);
            started=true;
            if(begin.Get("turn").Str("id",110)=="")throw new AnswerUnconfirmed();
            choices[id]=(model.Id,effort,tier);
            send(new{kind="accepted",rid,project,thread=id,desktop=true,parallel=true,inherited,queued=false});
            Broadcast?.Invoke(new{kind="changed",project,thread=id});
        }finally{
            newWriters.Release();
            if(!started){
                if(registered)CloseWriter(id,writer,false);
                writer.Dispose();
            }
        }
    }
}
