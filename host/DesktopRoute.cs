using Windows.System;

namespace UmiLink;

internal static class DesktopRoute
{
    // Windows must resolve the URI to the official app. Never put a path,
    // message, provider name or caller-supplied protocol in an activation.
    internal static Uri? Address(string id)=>id.Length==36&&Guid.TryParseExact(id,"D",out var thread)&&thread!=Guid.Empty
        ?new Uri("codex://threads/"+thread.ToString("D")):null;
    internal static async Task<bool> Open(string id,Func<bool> stillAllowed)
    {
        if(Address(id) is not {} uri||!CodexWindow.InteractiveDesktop())return false;
        foreach(var family in CodexInstall.DesktopFamilies){
            try{
                if(await Launcher.QueryUriSupportAsync(uri,LaunchQuerySupportType.Uri,family)!=LaunchQuerySupportStatus.Available)continue;
                if(!stillAllowed()||!CodexWindow.InteractiveDesktop())return false;
                return await Launcher.LaunchUriAsync(uri,new LauncherOptions{TargetApplicationPackageFamilyName=family});
            }catch(Exception){return false;}
        }
        return false;
    }
}

internal sealed partial class CodexEngine
{
    // DesktopFirst is a local Windows preference. A phone can opt out for a
    // send but cannot enable window activation by supplying its own flag.
    private bool DesktopFirst=>storage.Current.DesktopFirst&&rpc.Desktop;
    internal Func<string,Func<bool>,Task<bool>> OpenDesktopThread {get;init;}=DesktopRoute.Open;
    internal event Action<string>? DesktopNotice;

    // Only the local Windows shell calls this method. A request is attached
    // to the precise writer and turn the user saw, never the next one.
    internal async Task OpenFromWindows(JsonElement p)
    {
        string id=p.Str("thread",110),action=p.Str("action",16);
        if(DesktopRoute.Address(id)==null)throw new InvalidOperationException("Không nhận diện được hội thoại.");
        using(await mutations.Enter(id,stopQuestions.Token)){
            if(!localWriters.TryGetValue(id,out var owner)){
                if(action=="cancel")return;
                if(action!="")throw new InvalidOperationException("Lượt đã kết thúc. Bạn có thể mở chat trên Codex PC.");
                if(!await OpenDesktopThread(id,()=>!stopQuestions.IsCancellationRequested&&!localWriters.ContainsKey(id)))
                    throw new InvalidOperationException("Không mở được Codex Desktop. Hãy mở lại chat trên PC.");
                return;
            }
            var turn=p.Str("expectedTurnId",110);
            if(turn==""||!active.TryGetValue(id,out var run)||run.Turn!=turn||run.Project!=p.Str("project",40))
                throw new InvalidOperationException("Chat đang chuyển lượt. Hãy kiểm tra lại trước khi mở.");
            if(action=="cancel"){
                owner.OpenAfterTurn="";Refresh();return;
            }
            if(action is not ("after" or "interrupt")||action=="interrupt"&&!p.Is("confirmed"))
                throw new InvalidOperationException("Chọn mở khi xong hoặc xác nhận dừng lượt này.");
            owner.OpenAfterTurn=turn;
            if(action=="interrupt"){
                try{await owner.Rpc.Request("turn/interrupt",new{threadId=id,turnId=turn},10);}
                catch{owner.OpenAfterTurn="";throw;}
            }
            Refresh();
        }
    }

    private async Task OpenReleasedChat(string id)
    {
        try{
            using(await mutations.Enter(id,stopQuestions.Token)){
                if(stopQuestions.IsCancellationRequested||localWriters.ContainsKey(id)||active.ContainsKey(id)||
                   changingThreads.ContainsKey(id)||!scopes.TryGetValue(id,out var project))return;
                await CheckDesktopThread(id,Project(project));
                if(stopQuestions.IsCancellationRequested)return;
                if(await OpenDesktopThread(id,()=>!stopQuestions.IsCancellationRequested&&!localWriters.ContainsKey(id)))return;
            }
        }catch(OperationCanceledException)when(stopQuestions.IsCancellationRequested){return;}
        catch(Exception){/* The turn is already finished. Never resubmit it. */}
        DesktopNotice?.Invoke("Đã trả chat về PC. Hãy chọn Thử lại trong Codex Desktop.");
    }

    private async Task<bool> RequestDesktop(QueuedInputs.Entry entry,Func<bool> usable,CancellationToken stop)
    {
        if(!DesktopFirst||!usable()||!entry.OfferDesktop(Json.Now))return false;
        using var launch=CancellationTokenSource.CreateLinkedTokenSource(stop);
        launch.CancelAfter(TimeSpan.FromSeconds(3));
        bool Allowed()=>!launch.IsCancellationRequested&&DesktopFirst&&usable()&&Json.Now-entry.Row.Sent is >=0 and <8000;
        try{return await OpenDesktopThread(entry.Row.Thread,Allowed).WaitAsync(launch.Token);}
        catch(OperationCanceledException)when(stop.IsCancellationRequested){throw;}
        catch(OperationCanceledException){return true;}
        catch(Exception){return false;}
    }

    // A loaded Desktop may drain an idle thread before the first queue
    // poll. Reveal it only after its original client ID appears in history.
    private async Task RevealConsumed(QueuedInputs.Entry entry)
    {
        var job=entry.Row;
        var id=job.Thread;
        bool Usable()=>Live(entry)&&!localWriters.ContainsKey(id)&&!active.ContainsKey(id);
        if(!DesktopFirst||!entry.WantsDesktop(Json.Now)||!Usable())return;
        try{
            await CheckDesktopThread(id,Project(job.Project));
            if(!Usable()||await Receipt(id,job.Id)=="")return;
            await RequestDesktop(entry,Usable,stopQuestions.Token);
        }catch(Exception){/* Showing a delivered chat must never requeue a message. */}
    }

    // Returning false permits the existing background consumer to proceed.
    // It re-reads the exact queue and permissions before acquiring a writer.
    private async Task<bool> OfferToDesktop(MessageSchedule.Job job,CancellationToken stop)
    {
        var id=job.Thread;
        if(!DesktopFirst||trackedInputs.Find(job.Id) is not {} entry||entry.Row!=job||!entry.WantsDesktop(Json.Now))return false;
        bool Unavailable()=>!Live(entry)||localWriters.ContainsKey(id)||active.ContainsKey(id)||RecentlyActive(job);
        if(Unavailable())return true;
        var folder=Project(job.Project);
        await CheckDesktopThread(id,folder);
        var queue=await rpc.Request("thread/queue/list",new{threadId=id,limit=100},6);
        if(Unavailable()||LiveHead(id,queue)!=job)return true;
        if(!DesktopFirst||Json.Now-job.Sent>=8000)return false;
        // Activation is not a delivery receipt. The queue entry is the only
        // copy. Wait outside all mutation and process-startup slots.
        if(await RequestDesktop(entry,()=>!Unavailable(),stop)){
            for(int i=0;i<32;i++){
                if(Unavailable())return true;
                await Task.Delay(200,stop);
            }
        }
        return Unavailable();
    }
}
