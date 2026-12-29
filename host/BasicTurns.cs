using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace UmiLink;

internal sealed partial class CodexEngine
{
    // A basic (non-Desktop) turn uses a private stdio session. Leaving the
    // session loaded after completion would keep the Codex writer lock and
    // block a later visit from Desktop, even after thread/unsubscribe.
    private readonly ConcurrentDictionary<string,CodexRpc> basicWriters=new();
    private CodexRpc Writer(string id)=>basicWriters.TryGetValue(id,out var writer)&&writer.Alive
        ?writer:throw new InvalidOperationException("Lượt này đã kết thúc. Hãy mở lại hội thoại.");

    private void CloseBasic(string id,CodexRpc writer,bool disconnected)
    {
        if(!basicWriters.TryRemove(new KeyValuePair<string,CodexRpc>(id,writer)))return;
        writer.Dispose();
        var wasActive=active.TryRemove(id,out var run);
        foreach(var item in pending.Where(x=>x.Value.Source==writer))pending.TryRemove(item.Key,out _);
        if(wasActive&&disconnected&&run!=null)
            Broadcast?.Invoke(new {kind="done",thread=id,project=run.Project,status="failed",error="Mất kết nối với phiên Codex của lượt này."});
        if(!stopQuestions.IsCancellationRequested)Refresh();
    }
    private async Task RetireBasic(string id,CodexRpc writer,bool disconnected)
    {
        // Do not close the input or wait for the process on its own event pump.
        await Task.Yield();
        await mutations.WaitAsync();
        try{CloseBasic(id,writer,disconnected);}
        finally{mutations.Release();}
    }
    private async Task StartBasic(JsonElement p,Folder f,string id,string rid,string text,object[] input,Func<bool> allowed,Action<object> send)
    {
        var project=f.Id;
        var modelId=p.Str("model",100);
        var model=modelId!=""?models.FirstOrDefault(m=>m.Id==modelId):models.FirstOrDefault(m=>m.Default)??models.FirstOrDefault();
        if(model==null)throw new InvalidOperationException("Mô hình này không còn khả dụng. Hãy chọn lại trên PC.");
        var (effort,tier)=model.Resolve(p);
        var fresh=id=="";
        if(!fresh&&(!Own(id)||active.ContainsKey(id)||basicWriters.ContainsKey(id)))
            throw new InvalidOperationException("Hãy chờ lượt hiện tại kết thúc trước khi gửi.");
        // Bound the number of child processes independently of transport.
        if(basicWriters.Count>=8)throw new InvalidOperationException("PC đang chạy nhiều tác vụ. Hãy chờ một lượt kết thúc.");
        var writer=new CodexRpc();
        bool registered=false,started=false;
        writer.Event+=(method,data,request)=>{
            if(!registered||!basicWriters.TryGetValue(id,out var bound)||bound!=writer||data.Str("threadId")!=id){
                if(request.ValueKind!=JsonValueKind.Undefined)_=writer.Deny(request.Clone());
                return;
            }
            try{OnEvent(writer,method,data,request);}
            finally{if(method=="turn/completed")_=RetireBasic(id,writer,false);}
        };
        writer.Disconnected+=()=>{if(registered)_=RetireBasic(id,writer,true);};
        try{
            await writer.Start(storage.Dir);
            if(!allowed()||stopQuestions.IsCancellationRequested)return;
            var config=new Dictionary<string,object?> {["cwd"]=f.Path,["sandbox"]=f.Write?"workspace-write":"read-only",
                ["approvalPolicy"]="on-request",["approvalsReviewer"]="user"};
            if(!fresh){config["threadId"]=id;config["excludeTurns"]=true;}
            model.Apply(config,effort,tier,false);
            var response=await writer.Request(fresh?"thread/start":"thread/resume",config);
            var thread=response.Get("thread");var returned=thread.Str("id");
            if(!Guid.TryParseExact(returned,"D",out _)||!fresh&&returned!=id||!SameFolder(thread.Str("cwd"),f))
                throw new InvalidOperationException("Codex trả về sai hội thoại hoặc thư mục dự án.");
            if(response.Get("sandbox").Str("type")!=(f.Write?"workspaceWrite":"readOnly"))
                throw new InvalidOperationException("Codex chưa áp dụng đúng quyền của dự án. Đã chặn gửi.");
            if(!allowed()||stopQuestions.IsCancellationRequested)return;
            id=returned;
            if(!basicWriters.TryAdd(id,writer))throw new InvalidOperationException("Đã có lượt chạy trong hội thoại này.");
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
            if(allowed())send(new {kind="accepted",thread=id,project,rid,model=model.Id,effort,serviceTier=tier,turn=result.Get("turn").Str("id")});
            Broadcast?.Invoke(new {kind="changed",project,thread=id});
        }
        finally{
            if(!registered)writer.Dispose();
            else if(!started)CloseBasic(id,writer,false);
        }
    }
}
