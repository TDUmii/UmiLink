using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace UmiLink;

internal sealed partial class CodexEngine
{
    // Both basic turns and background queue consumers must release their
    // private stdio process after completion. Unsubscribe alone retains the
    // writer lock. A scheduled Desktop turn never grants basic ownership.
    private sealed record LocalWriter(CodexRpc Rpc,bool Scheduled=false)
    {
        internal volatile string OpenAfterTurn="";
    }
    private readonly ConcurrentDictionary<string,LocalWriter> localWriters=new();
    private bool ScheduledWriter(string id)=>localWriters.TryGetValue(id,out var entry)&&entry.Scheduled;
    private CodexRpc Writer(string id)=>localWriters.TryGetValue(id,out var entry)&&entry.Rpc.Alive
        ?entry.Rpc:throw new InvalidOperationException("Lượt này đã kết thúc. Hãy mở lại hội thoại.");

    private void CloseWriter(string id,CodexRpc writer,bool disconnected)
    {
        if(!localWriters.TryGetValue(id,out var entry)||entry.Rpc!=writer||
            !localWriters.TryRemove(new KeyValuePair<string,LocalWriter>(id,entry)))return;
        var wasActive=active.TryRemove(id,out var run);
        foreach(var item in pending.Where(x=>x.Value.Source==writer))pending.TryRemove(item.Key,out _);
        if(wasActive&&disconnected&&run!=null)
            Broadcast?.Invoke(new {kind="done",thread=id,project=run.Project,status="failed",error="Mất kết nối với phiên Codex của lượt này."});
        if(!disconnected&&!stopQuestions.IsCancellationRequested&&entry.OpenAfterTurn!="")
            _=OpenReleasedChat(id);
        if(!stopQuestions.IsCancellationRequested)Refresh();
    }
    private async Task RetireWriter(string id,CodexRpc writer,bool disconnected)
    {
        // Do not close the input or wait for the process on its own event pump.
        await Task.Yield();
        bool scheduled=ScheduledWriter(id);
        if(scheduled)await writer.DisposeAsync();
        using(await mutations.Enter(id)){
            // Basic sends wait for the turn/start acknowledgement under
            // this lock, even if turn/completed arrived exceptionally early.
            if(!scheduled)writer.Dispose();
            CloseWriter(id,writer,disconnected);
        }
    }
    // The writer for a basic turn is already local. Target that exact turn,
    // never resume a thread or silently start a replacement when it ended.
    internal static Dictionary<string,object?> TurnModeParameters(string id,string turn,ModelOptions model,JsonElement p)
    {
        if(string.IsNullOrWhiteSpace(turn)||turn!=p.Str("expectedTurnId",110)||p.Str("model",100)!=model.Id)
            throw new InvalidOperationException("Lượt đã thay đổi. Hãy chọn lại cài đặt trong lượt hiện tại.");
        var (effort,tier)=model.Resolve(p);
        var changes=new Dictionary<string,object?> {["threadId"]=id,["turnId"]=turn};
        if(p.Is("changeModel"))changes["model"]=model.Id;
        if((p.Is("changeModel")||p.Is("changeEffort"))&&effort!="")changes["effort"]=effort;
        if(p.Is("changeModel")||p.Is("changeSpeed"))changes["serviceTier"]=tier;
        if(changes.Count<=2)throw new InvalidOperationException("Chọn cài đặt muốn thay đổi.");
        return changes;
    }
    private async Task ChangeBasicMode(JsonElement p,Folder folder,Func<bool> allowed,Action<object> send)
    {
        string id=p.Str("thread",110),rid=p.Str("rid",80);
        if(!Guid.TryParseExact(rid,"D",out _)||!Guid.TryParseExact(id,"D",out _))throw new InvalidOperationException("Không nhận diện được lượt này.");
        using(await mutations.Enter(id,stopQuestions.Token)){
            if(!allowed()||storage.Current.Paused||!Projects().Contains(folder)||!(Own(id)||ScheduledWriter(id))||scopes.GetValueOrDefault(id)!=folder.Id||
                changingThreads.ContainsKey(id)||!active.TryGetValue(id,out var current)||current.Project!=folder.Id)
                throw new InvalidOperationException("Lượt này đã kết thúc hoặc quyền đã thay đổi. Chưa đổi cài đặt.");
            var model=models.FirstOrDefault(m=>m.Id==p.Str("model",100))??throw new InvalidOperationException("Mô hình không còn khả dụng.");
            var settings=TurnModeParameters(id,current.Turn,model,p);
            if(!choices.TryGetValue(id,out var previous)||(!p.Is("changeModel")&&previous.Model!=model.Id))
                throw new InvalidOperationException("Mô hình đã thay đổi. Hãy mở lại hội thoại.");
            var (effort,tier)=model.Resolve(p);
            if(!settings.ContainsKey("effort"))effort=previous.Effort;
            if(!settings.ContainsKey("serviceTier"))tier=previous.Tier;
            var writer=Writer(id);
            if(!allowed())return;
            JsonElement reply;
            try{reply=await writer.Request("turn/settings/update",settings,9);}
            catch(InvalidOperationException ex)when(ex.Message.Contains("step_model_switching",StringComparison.OrdinalIgnoreCase)||
                ex.Message.Contains("method not found",StringComparison.OrdinalIgnoreCase)){
                throw new InvalidOperationException("Phiên Codex này chưa hỗ trợ đổi giữa lượt. Cập nhật Codex trên PC rồi thử trong lượt sau.");
            }
            catch(InvalidOperationException ex)when(ex.Message.Contains("fallback metadata",StringComparison.OrdinalIgnoreCase)){
                throw new InvalidOperationException("Codex chưa có đủ thông tin về mô hình để đổi giữa lượt. Hãy chọn mô hình trong danh sách của PC cho lượt sau.");
            }
            if(reply.Str("status")!="applied")throw new InvalidOperationException("Codex không còn xử lý lượt này. Chưa áp dụng thay đổi.");
            choices[id]=(model.Id,effort,tier);
            if(allowed()&&Projects().Contains(folder))send(new{kind="desktopModeResult",rid,project=folder.Id,thread=id,
                turn=current.Turn,model=model.Id,effort,serviceTier=tier,applied=true});
            Broadcast?.Invoke(new{kind="modeChanged",thread=id,project=folder.Id,model=model.Id,effort,serviceTier=tier});
        }
    }
    internal static Dictionary<string,object?> BasicThreadParameters(Folder f,string id,ModelOptions model,string effort,string tier)
    {
        var config=new Dictionary<string,object?> {["cwd"]=f.Path,["sandbox"]=f.Write?"workspace-write":"read-only",
            ["approvalPolicy"]="on-request",["approvalsReviewer"]="user"};
        if(id!=""){config["threadId"]=id;config["excludeTurns"]=true;}
        model.Apply(config,effort,tier,turn:false,liveUpdates:true);
        return config;
    }
    private readonly SemaphoreSlim basicStartup=new(1,1);
    private async Task StartBasic(JsonElement p,Folder f,string id,string rid,string text,object[] input,Func<bool> allowed,Action<object> send)
    {
        // Check the per-host basic-writer cap atomically across different chats.
        await basicStartup.WaitAsync(stopQuestions.Token);
        try{if(allowed())await StartBasicCore(p,f,id,rid,text,input,allowed,send);}
        finally{basicStartup.Release();}
    }
    private async Task StartBasicCore(JsonElement p,Folder f,string id,string rid,string text,object[] input,Func<bool> allowed,Action<object> send)
    {
        var project=f.Id;
        var modelId=p.Str("model",100);
        var model=modelId!=""?models.FirstOrDefault(m=>m.Id==modelId):models.FirstOrDefault(m=>m.Default)??models.FirstOrDefault();
        if(model==null)throw new InvalidOperationException("Mô hình này không còn khả dụng. Hãy chọn lại trên PC.");
        var (effort,tier)=model.Resolve(p);
        var fresh=id=="";
        if(!fresh&&(!Own(id)||active.ContainsKey(id)||localWriters.ContainsKey(id)))
            throw new InvalidOperationException("Hãy chờ lượt hiện tại kết thúc trước khi gửi.");
        // Bound the number of child processes independently of transport.
        if(localWriters.Values.Count(w=>!w.Scheduled)>=8)throw new InvalidOperationException("PC đang chạy nhiều tác vụ. Hãy chờ một lượt kết thúc.");
        var writer=new CodexRpc();
        bool registered=false,started=false;
        writer.Event+=(method,data,request)=>{
            if(!registered||!localWriters.TryGetValue(id,out var bound)||bound.Rpc!=writer||data.Str("threadId")!=id){
                if(request.ValueKind!=JsonValueKind.Undefined)_=writer.Deny(request.Clone());
                return;
            }
            try{OnEvent(writer,method,data,request);}
            finally{if(method=="turn/completed")_=RetireWriter(id,writer,false);}
        };
        writer.Disconnected+=()=>{if(registered)_=RetireWriter(id,writer,true);};
        try{
            await writer.Start(storage.Dir);
            if(!allowed()||stopQuestions.IsCancellationRequested)return;
            var config=BasicThreadParameters(f,id,model,effort,tier);
            var response=await writer.Request(fresh?"thread/start":"thread/resume",config);
            var thread=response.Get("thread");var returned=thread.Str("id");
            if(!Guid.TryParseExact(returned,"D",out _)||!fresh&&returned!=id||!SameFolder(thread.Str("cwd"),f))
                throw new InvalidOperationException("Codex trả về sai hội thoại hoặc thư mục dự án.");
            if(response.Get("sandbox").Str("type")!=(f.Write?"workspaceWrite":"readOnly"))
                throw new InvalidOperationException("Codex chưa áp dụng đúng quyền của dự án. Đã chặn gửi.");
            if(!allowed()||stopQuestions.IsCancellationRequested)return;
            id=returned;
            if(!localWriters.TryAdd(id,new(writer)))throw new InvalidOperationException("Đã có lượt chạy trong hội thoại này.");
            registered=true;
            if(stopQuestions.IsCancellationRequested)return;
            if(!writer.Alive)throw new IOException("Không kết nối được với phiên Codex.");
            Remember(id,f);TrackFile(thread);
            if(fresh&&storage.Current.Library&&threadTitles.GetValueOrDefault(id)=="Hội thoại mới")
                threadTitles[id]=Json.Limit(Regex.Replace(text,@"\s+"," "),95);
            send(new {kind="opening",project,thread=id,rid,fresh,title=Json.Limit(text,95)});
            var turnRequest=new Dictionary<string,object?> {["threadId"]=id,["input"]=input,["approvalPolicy"]="on-request",["clientUserMessageId"]=rid};
            model.Apply(turnRequest,effort,tier,true);
            if(!allowed()||stopQuestions.IsCancellationRequested)return;
            var result=await writer.Request("turn/start",turnRequest);
            started=true;
            choices[id]=(model.Id,effort,tier);
            send(new {kind="accepted",thread=id,project,rid,model=model.Id,effort,serviceTier=tier,turn=result.Get("turn").Str("id")});
            Broadcast?.Invoke(new {kind="changed",project,thread=id});
        }
        finally{
            if(!registered)writer.Dispose();
            else if(!started){CloseWriter(id,writer,false);writer.Dispose();}
        }
    }
}
