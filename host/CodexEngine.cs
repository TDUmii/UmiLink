using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;

namespace UmiLink;

internal sealed partial class CodexEngine(Storage storage) : IDisposable
{
    private sealed record Pending(CodexRpc Source,JsonElement Request, string Thread, string Project, string Turn, ReplyCard Card);
    private sealed record Running(string Thread, string Turn, string Project, long Started);
    private readonly ConcurrentDictionary<string,string> sessionFiles=new();
    private readonly ConcurrentDictionary<string,(string Model,string Effort,string Tier)> choices=new();
    private readonly ConcurrentDictionary<string, Running> active = new();
    private readonly ConcurrentDictionary<string, Pending> pending = new();
    private readonly ConcurrentDictionary<string,string> threadTitles=new();
    private readonly SemaphoreSlim desktopInput=new(1,1);
    private readonly ChoiceConfirmation choiceConfirmation=new();
    private readonly DeliveryReceipts receipts=new();
    private readonly CancellationTokenSource stopQuestions=new();
    private volatile ReplyCard? desktopCard;
    private int watcherStarted;
    public Func<bool>? DesktopMonitoring;
    private bool CanSeeQuestions=>storage.Current is {Library:true,DesktopQuestions:true} && DesktopMonitoring?.Invoke()==true;
    private ReplyCard[] Cards()
    {
        var linked=pending.Values.Select(p=>p.Card).OrderBy(c=>c.Created).ToList();
        if(desktopCard is {} desk&&CanSeeQuestions)linked.Add(desk);
        return linked.ToArray();
    }
    public void RefreshQuestions()
    {
        if(!CanSeeQuestions){desktopCard=null;choiceConfirmation.Clear();}
        Refresh();
    }
    private async Task WatchQuestions()
    {
        int misses=0;
        while(!stopQuestions.IsCancellationRequested)
        {
            try
            {
                if(CanSeeQuestions&&await desktopInput.WaitAsync(0))
                {
                    try
                    {
                        var form=DesktopQuestions.Current(desktopCard);
                        if(form==null)
                        {
                            if(++misses>=2&&desktopCard!=null){desktopCard=null;Refresh();QuestionClosed();}
                        }
                        else
                        {
                            misses=0;
                            if(form.Ticket!=desktopCard?.Ticket&&CanSeeQuestions)
                            {
                                choiceConfirmation.Clear();
                                var matches=threadTitles.Where(t=>t.Value==form.Document&&scopes.ContainsKey(t.Key)).Take(2).ToArray();
                                string thread=matches.Length==1?matches[0].Key:"";
                                var project=scopes.GetValueOrDefault(thread,"");
                                desktopCard=DesktopQuestions.ToCard(form,thread,project);
                                Refresh();
                            }
                        }
                    }
                    finally{desktopInput.Release();}
                }
                if(!CanSeeQuestions&&desktopCard!=null){desktopCard=null;choiceConfirmation.Clear();Refresh();}
            }
            catch(Exception) { if(++misses>=3&&desktopCard!=null){desktopCard=null;choiceConfirmation.Clear();Refresh();} }
            try{await Task.Delay(desktopCard==null?2100:1200,stopQuestions.Token);}catch(OperationCanceledException){return;}
        }
    }
    private async Task<bool> ReplyDesktop(JsonElement p,string ticket,Func<bool> allowed,Action<object> send,string actor,bool remote)
    {
        await desktopInput.WaitAsync();
        try
        {
            if(desktopCard is not {} c||ticket!=c.Ticket||c.Thread!=p.Str("thread")||c.Project!=p.Str("project")||!CanSeeQuestions||!allowed())
                throw new InvalidOperationException("Câu hỏi không còn chờ phản hồi.");
            var rid=p.Str("rid",80);
            bool Access()=>Authorized(actor,remote)&&!storage.Current.Paused&&CanSeeQuestions&&allowed();
            bool choice=p.Is("confirmVisibleChoice")&&DesktopQuestions.DirectChoice(c,p)&&Access();
            int index=choice?Array.IndexOf(c.Questions[0].Options,p.Get("answers").Str("reply",4097)):-1;
            string token=p.Str("choiceToken",64);
            bool confirmed=token!=""&&choice&&choiceConfirmation.Consume(actor,remote,ticket,index,token,Json.Now);
            if(token!=""&&!confirmed)throw new InvalidOperationException("Xác nhận đã hết hạn hoặc lựa chọn đã thay đổi. Kiểm tra lại câu trả lời rồi nhấn gửi.");
            bool Allowed()=>CanSeeQuestions&&allowed()&&(!confirmed||Access());
            bool CanObserve(){
                var prefs=storage.Current;
                return !stopQuestions.IsCancellationRequested&&prefs is {Library:true,DesktopQuestions:true,Paused:false}&&
                    (actor==WindowsOwner||prefs.Paired.Any(d=>d.Kid==actor&&(!remote||prefs.Internet&&d.Internet&&d.Provisioned)))&&
                    (!confirmed||Authorized(actor,remote));
            }
            try{
                await Task.Run(()=>DesktopQuestions.Respond(c,p,Allowed,()=>DesktopQuestions.Current(c),
                    phase=>{if(Allowed())send(new{kind="decisionProgress",rid,ticket,phase});},choice?()=>confirmed&&Access():null,CanObserve));
            }catch(VisibleChoiceRequired e)when(choice&&!confirmed&&Access()){
                var challenge=choiceConfirmation.Issue(actor,remote,ticket,index,Json.Now);
                send(new{kind="error",op="decision",rid,ticket,choiceToken=challenge,message=e.Message});
                return false;
            }catch(Exception e)when(e is System.Windows.Automation.ElementNotAvailableException or
                System.Runtime.InteropServices.COMException or System.Windows.Automation.ElementNotEnabledException){
                throw new InvalidOperationException("Bảng câu hỏi trên PC vừa thay đổi. Chưa xác nhận được kết quả.");
            }
            desktopCard=null;Refresh();QuestionClosed();return true;
        }
        finally{desktopInput.Release();}
    }
    private readonly ConcurrentDictionary<string, string> scopes = new();
    private readonly ConcurrentDictionary<string, long> sends = new();
    private readonly LiveHistory historyFeed=new();
    private readonly SteerLane steeringLane=new();
    private readonly MediaDeltas mediaDeltas=new();
    public bool Delivering=>mutations.Busy||!modeLocks.IsEmpty||steeringLane.Any||timedInputs.Any||wakeups.Any||ThreadBatchBusy||Volatile.Read(ref managing)!=0;
    private readonly ChatOperations mutations=new();
    private readonly SemaphoreSlim boot = new(1,1);
    private readonly SemaphoreSlim indexing = new(1,1);
    private volatile Folder[] listed=[];
    private volatile bool libraryReady;
    private int revision;
    private Folder[] Projects()
    {
        var saved=storage.Current;
        return !saved.Library ? saved.Folders : saved.Folders.Concat(listed).DistinctBy(f=>Normalize(f.Path),StringComparer.OrdinalIgnoreCase).ToArray();
    }
    private volatile string status = "starting";
    private volatile string error = "";
    private volatile ModelOptions[] models = [];
    private volatile string[] recent = [];
    private CodexRpc rpc = new();
    public event Action<object>? Broadcast;
    public event Action? AdminChanged;
    public event Action<string>? Notice;
    public int ActiveCount => Math.Max(active.Count,localWriters.Count);
    public string[] Recent => recent;
    public bool Busy(string project) => active.Values.Any(r=>r.Project==project);
    public bool BusyPath(string path)=>Projects().Any(f=>SameFolder(path,f)&&Busy(f.Id));
    public object State() => new {kind="state", status, error, models,composerHints=true,deliveryReceipts=true,parallelChats=true,threadJobs=threadJobs!=null,turnModes=true,desktopModes=rpc.Desktop,desktopRuntime=rpc.Desktop, desktopFirst=DesktopFirst, library=storage.Current.Library, libraryReady, revision,desktopActive,active=active.Values.ToArray(),
        desktopHandoff=true,openingAfter=localWriters.Where(k=>k.Value.OpenAfterTurn!="").Select(k=>k.Key).ToArray(),
        completions=completions.View(Json.Now,row=>scopes.GetValueOrDefault(row.Thread)==row.Project),
        pending=Cards(), projects=Projects().Select(p=>new {p.Id,p.Name,p.Write}).ToArray()};
    public void Refresh() => Broadcast?.Invoke(State());
    public async Task Start()
    {
        if(Interlocked.Exchange(ref watcherStarted,1)==0){_=Task.Run(WatchQuestions);_=Task.Run(WatchSchedule);_=Task.Run(VerifySchedules);_=Task.Run(WatchDesktopActivity);}
        if (!await boot.WaitAsync(0)) return;
        try
        {
            if (ActiveCount != 0||Delivering) return;
            historyFeed.Reset();mediaDeltas.Reset();rpc.Dispose(); pending.Clear(); scopes.Clear(); sessionFiles.Clear();activity.Clear();completions.Clear();desktopActive=[]; choices.Clear();trackedInputs.Clear();
            composer.Clear();status="starting"; error=""; Refresh();
            var r = rpc = new CodexRpc();
            r.Event += (method,data,request)=>OnEvent(r,method,data,request);
            r.Disconnected += () =>
            {
                if (r!=rpc) return;
                status="error"; error="Codex đã ngắt kết nối. Mở Umi Link trên PC để thử lại.";
                Refresh();
            };
            await r.Start(storage.Dir);
            var list = await r.Request("model/list", new { limit=80 });
            JsonElement config=default;
            try { config=(await r.Request("config/read",new {includeLayers=false},5)).Get("config"); }
            catch(Exception e) when(e is InvalidOperationException or TimeoutException){ }
            models=ModelOptions.Read(list,config);
            status="ready"; Refresh();QuotaChanged?.Invoke();
            await UpdateRecent();
        }
        catch(Exception ex) { status="error"; error=Json.ShortError(ex); Refresh(); }
        finally { boot.Release(); }
    }

    private static readonly string[] Sources = ["cli","vscode","appServer","exec"];
    public async Task UpdateRecent()
    {
        try
        {
            var result = await rpc.Request("thread/list", new { limit=100, modelProviders=Array.Empty<string>(),
                sourceKinds=Sources, useStateDbOnly=true, sortKey="updated_at" });
            recent = result.Values("data").Select(x=>Normalize(x.Str("cwd"))).Where(IsLocal)
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(30).Where(Directory.Exists).ToArray();
            AdminChanged?.Invoke();
        }
        catch { }
    }
    public static string Normalize(string path) => Path.TrimEndingDirectorySeparator(path.StartsWith(@"\\?\") ? path[4..] : path);
    public static bool IsLocal(string path) => path.Length>3 && Path.IsPathFullyQualified(path) && path[1]==':' && !path.Contains('\0');
    private static bool SameFolder(string path, Folder f) => string.Equals(Normalize(path),Normalize(f.Path),StringComparison.OrdinalIgnoreCase);
    private Folder Project(string id) => Projects().FirstOrDefault(f=>f.Id==id) ?? throw new InvalidOperationException("Dự án chưa được chia sẻ trên PC.");
    public async Task UpdateAccess(Action update)
    {
        using(await mutations.Enter())
        {
            update(); RestrictSchedules(); sessionFiles.Clear();activity.Clear();completions.Clear();desktopActive=[]; Interlocked.Increment(ref revision);trackedInputs.Clear();choiceConfirmation.Clear();historyFeed.Reset();
            composer.Clear();
            if(!storage.Current.Library){listed=[];libraryReady=false;desktopCard=null;threadTitles.Clear();}
            else listed=listed.Where(f=>f.Id.StartsWith("pc-",StringComparison.Ordinal)).ToArray();
            Refresh();
        }
    }
    private bool Own(string id) => storage.Current.Own.Contains(id);
    private void Remember(string thread, Folder f)
    {
        if (!Own(thread)) storage.Change(s=>s with { Own=s.Own.Prepend(thread).Take(2000).ToArray() });
        scopes[thread]=f.Id;
    }
    private async Task CheckScope(string id, Folder f)
    {
        if (id.Length<8 || id.Length>100 || !Regex.IsMatch(id, "^[a-zA-Z0-9_-]+$")) throw new InvalidOperationException("Mã hội thoại không hợp lệ.");
        if (scopes.TryGetValue(id,out var known) && known==f.Id) return;
        var r=await rpc.Request("thread/read",new {threadId=id,includeTurns=false});
        if (!SameFolder(r.Get("thread").Str("cwd"), f)) throw new InvalidOperationException("Hội thoại nằm ngoài dự án đã chọn.");
        scopes[id]=f.Id;
        TrackFile(r.Get("thread"));
    }
    private void TrackFile(JsonElement thread)
    {
        var id=thread.Str("id",110);
        if(id.Length>0)threadTitles[id]=Title(thread);
        var file=ActivityView.SessionFile(DesktopLibrary.Home,id,thread.Str("path",4096));
        if(file!=null)sessionFiles[id]=file;
    }
    internal static string Title(JsonElement t)
    {
        var title = t.Str("name",160).Trim();
        if (title=="") title=UserText(t.Str("preview",4000)).Trim();
        title=Json.Limit(title,160);
        return title=="" ? "Hội thoại mới" : Regex.Replace(title,@"\s+"," ");
    }
    internal static string UserText(string text)
    {
        const string marker="# My request:";
        int at=text.IndexOf(marker,StringComparison.Ordinal);
        if(at>=0 && (at==0 || text[..at].Contains("# Files mentioned by the user:",StringComparison.Ordinal)
            || text[..at].Contains("# Context from my IDE:",StringComparison.Ordinal)))text=text[(at+marker.Length)..].TrimStart();
        return text;
    }
    private async Task Library(JsonElement p,string rid,Action<object> send,Func<bool> allowed)
    {
        var archived=p.Is("archived");var cursor=p.Str("cursor",3000);
        await indexing.WaitAsync();
        try
        {
            if(!storage.Current.Library||!allowed())throw new InvalidOperationException("Bật đồng bộ thanh bên trong mục Dự án trên PC.");
            var before=revision;
            var layout=await Task.Run(()=>DesktopLibrary.Read(DesktopLibrary.Home));
            var page=await rpc.Request("thread/list",new {limit=100,archived,cursor=cursor==""?null:cursor,sourceKinds=Sources,
                modelProviders=Array.Empty<string>(),sortKey="updated_at",useStateDbOnly=true});
            var view=DesktopLibrary.Build(layout,storage.Current.Folders,page,archived,Own);
            using(await mutations.Enter())
            {
                if(!allowed()||!storage.Current.Library||revision!=before)return;
                var automatic=view.Folders.Where(f=>f.Id.StartsWith("pc-",StringComparison.Ordinal));
                var next=automatic.Concat(listed).DistinctBy(f=>f.Id).ToArray();
                var dirty=next.Length!=listed.Length||next.Any(f=>!listed.Contains(f));
                listed=next;
                foreach(var item in view.Rows)scopes[item.Id]=item.Project;
                foreach(var thread in page.Values("data"))TrackFile(thread);
                if(!archived&&!libraryReady&&view.Cursor==""){libraryReady=true;dirty=true;}
                if(dirty)Refresh();
                send(new {kind="library",rid,archived,append=cursor!="",view.Groups,view.Sections,view.Rows,view.Cursor,revision});
            }
        }
        finally{indexing.Release();}
    }
    public async Task Handle(JsonElement p, Action<object> send, Func<bool> allowed,string actor=WindowsOwner,bool remote=false)
    {
        string op=p.Str("op",32), rid=p.Str("rid",80), project=p.Str("project",40), id=p.Str("thread",110);
        DeliveryReceipts.Entry? tracking=null;
        try
        {
            if (!allowed()) return;
            if (op=="sync") { send(State()); return; }
            if(op is "deliveryStatus" or "send" or "steer" or "decision"){
                bool query=op=="deliveryStatus";
                var key=DeliveryReceipts.Scope.From(p,actor,query);
                if(query||key.Valid){
                    tracking=query?null:receipts.Begin(key,p.Is("desktop")||p.Is("parallel")||ScheduledWriter(id),remote);
                    if(tracking==null){
                        if(!storage.Current.Paused&&allowed()&&(project==""||Projects().Any(folder=>folder.Id==project)))
                            send(receipts.Lookup(key,Authorized(actor,remote)));
                        return;
                    }
                    // Record the outcome before trying the original transport.
                    // A new authenticated connection can read it after handoff.
                    var transmit=send;
                    send=packet=>{tracking.Record(packet);if(allowed())transmit(packet);};
                }
            }
            if(op=="unwatch"){historyFeed.Forget(actor,p.Str("watch",40));return;}
            if(op=="threadJobs"){await ThreadJobsCommand(p,actor,remote,rid,allowed,send);return;}
            if(op=="schedule"){await ScheduleCommand(p,actor,remote,rid,allowed,send);return;}
            if(op=="steerQueued"){await SteerExisting(p,actor,remote,allowed,send);return;}
            if(op=="decision"&&p.Str("ticket",60).StartsWith("desk-",StringComparison.Ordinal))
            {
                if(await ReplyDesktop(p,p.Str("ticket",60),allowed,send,actor,remote))
                    send(new {kind="decisionAck",rid,ticket=p.Str("ticket",60),accepted=p.Is("accept")});
                return;
            }
            if (status!="ready"&&!(op is "stop" or "decision" or "steer"&&localWriters.ContainsKey(id))) throw new InvalidOperationException("Codex đang khởi động hoặc đã mất kết nối.");
            if(op=="manageThreads"){await Manage(p,actor,remote,allowed,send);return;}
            if(op=="library"){await Library(p,rid,send,allowed);return;}
            var f=Project(project);
            if(op=="composerHints"){await ComposerHints(p,f,rid,actor,remote,allowed,send);return;}
            if(op=="turnMode"){await ChangeBasicMode(p,f,()=>allowed()&&(!ScheduledWriter(id)||Authorized(actor,remote)),send);return;}
            if(op=="desktopMode"){await DesktopModeCommand(p,f,actor,remote,allowed,send);return;}
            var cursor=p.Str("cursor",3000);
            if (op=="list")
            {
                var search=p.Str("search",200).Trim();
                bool indexed=!f.Path.Contains(@"\AppData\",StringComparison.OrdinalIgnoreCase);
                var result=await rpc.Request("thread/list",new { limit=35, archived=p.Is("archived"), cwd=f.Path, sourceKinds=Sources, modelProviders=Array.Empty<string>(),
                    cursor=cursor==""?null:cursor, sortKey="updated_at", useStateDbOnly=indexed, searchTerm=search==""?null:search });
                var rows=result.Values("data").Where(t=>SameFolder(t.Str("cwd"),f)&&!t.Is("ephemeral")&&t.Str("attachedToThreadId")=="").Select(t=>
                {
                    var tid=t.Str("id"); scopes[tid]=project; TrackFile(t);
                    return new { id=tid, title=Title(t), archived=p.Is("archived"),updated=t.Num("updatedAt")*1000, own=Own(tid), model=t.Str("model"), effort=t.Str("reasoningEffort",40) };
                }).ToArray();
                if (allowed() && Projects().Contains(f))
                    send(new {kind="threads", rid, project, rows, search, append=cursor!="", cursor=result.Str("nextCursor",3000)});
                return;
            }
            if(op=="commandDetail")
            {
                await CheckScope(id,f);
                var item=p.Str("item",200);
                if(item=="")throw new InvalidOperationException("Chưa xác định được lệnh.");
                var response=await rpc.Request("thread/turns/list",new {threadId=id,limit=8,sortDirection="desc",itemsView="full",cursor=cursor==""?null:cursor});
                var entry=response.Values("data").SelectMany(t=>t.Values("items"))
                    .FirstOrDefault(row=>row.Str("type")=="commandExecution"&&row.Str("id",200)==item);
                if(entry.ValueKind!=JsonValueKind.Object)throw new InvalidOperationException("Lệnh chưa có trong lịch sử. Hãy thử lại sau khi Codex ghi xong.");
                var detail=ActivityView.Describe(entry);
                if(allowed()&&Projects().Contains(f))send(new {kind="commandDetail",rid,thread=id,project,item,detail});
                return;
            }
            if (op=="photo")
            {
                await CheckScope(id,f);
                var index=p.Num("index");var item=p.Str("item",200);
                if(index<0||index>15||item=="")throw new InvalidOperationException("Không tìm thấy ảnh này.");
                var response=await rpc.Request("thread/turns/list",new {threadId=id,limit=8,sortDirection="desc",itemsView="full",cursor=cursor==""?null:cursor});
                var parent=response.Values("data").SelectMany(t=>t.Values("items")).FirstOrDefault(row=>row.Str("id",200)==item);
                var url=Attachment.Inline(parent).ElementAtOrDefault((int)index).Str("url",1_650_000);
                if(url=="")throw new InvalidOperationException("Không tải được ảnh. Hãy mở hội thoại trên PC.");
                if(allowed()&&Projects().Contains(f))send(new {kind="threadPhoto",rid,thread=id,project,url});
                return;
            }
            if (op=="read")
            {
                await CheckScope(id,f);
                var generation=Volatile.Read(ref revision);
                var (source,anchor)=HistoryCursor(cursor);
                var known=p.Str("known",64);
                QueuedView[]? queue=null;
                if(cursor==""&&Authorized(actor,remote)&&p.Is("desktopQueue")){
                    try{queue=await QueueState(id,actor);}catch(Exception e) when(e is InvalidOperationException or TimeoutException){ }
                }
                var file=cursor==""?sessionFiles.GetValueOrDefault(id):null;
                var mark=ActivityView.Stamp(file);
                bool permitted()=>allowed()&&generation==Volatile.Read(ref revision)&&status=="ready";
                bool observe=cursor==""&&p.Is("watch")&&mark.Length==24;
                var baseline=p.Str("baseline",40);
                LiveHistory.Page Track(PartView[]? rows)=>observe
                    ?historyFeed.Observe(actor,rid,project,id,file,mark,rows,baseline,permitted,send)
                    :new LiveHistory.Page(rows??[],null,false);
                if(known!=""&&mark==known)
                {
                    if(permitted()&&Projects().Contains(f)){
                        bool live=Track(null).Live;
                        if(!Authorized(actor,remote))queue=null;
                        if(permitted())send(new {kind="unchanged",rid,thread=id,project,queue,live});
                    }
                    return;
                }
                if(!allowed()||!Projects().Contains(f))return;
                var response=await rpc.Request("thread/turns/list",new {threadId=id,limit=8,sortDirection="desc",itemsView="full",cursor=source==""?null:source});
                if(permitted()){
                    try{ConfirmFromHistory(id,response);}
                    catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException){
                        // The verifier can retry a failed local write independently of the reader.
                    }
                }
                var page=History(response,source,anchor,new(f.Path,id,DesktopLibrary.Home));
                if (permitted() && Projects().Contains(f))
                {
                    choices.TryGetValue(id,out var used);
                    var delivery=Track(page.Rows);
                    if(!Authorized(actor,remote))queue=null;
                    if(!permitted())return;
                    send(new {kind="history",rid,thread=id,project,delivery.Rows,delivery.Live,delivery.Reuse,own=Own(id),append=cursor!="",
                        cursor=page.Cursor,cut=page.Cut,mark,queue,model=used.Model,effort=used.Effort,serviceTier=used.Tier});
                }
                return;
            }

            if(op is not ("send" or "steer" or "decision" or "stop"))throw new InvalidOperationException("Thao tác không được hỗ trợ.");
            // A new Desktop thread has a unique request ID, not a native thread ID yet.
            var lane=op=="send"&&p.Is("desktop")&&(id==""||p.Is("parallel"))?"new:"+rid:id;
            using(await mutations.Enter(lane,stopQuestions.Token))
            {
                if(actor!=WindowsOwner&&(op is "send" or "steer"))await Task.Yield();
                if(!allowed()||stopQuestions.IsCancellationRequested)return;
                f=Project(project);
                if(changingThreads.ContainsKey(id))throw new InvalidOperationException("PC đang cập nhật hội thoại này. Hãy mở lại khi xong.");
                // Existing Desktop sends validate project, thread identity and
                // archive status in CheckDesktopThread below. Avoid a duplicate RPC.
                var direct=(op is "send" or "steer")&&p.Is("desktop")&&!active.ContainsKey(id)&&Authorized(actor,remote);
                if(id!=""&&!direct)await CheckScope(id,f);
                if(ScheduledWriter(id)&&!Authorized(actor,remote))throw PermissionRequired();
                if (op=="stop")
                {
                    if (!active.TryGetValue(id,out var running) || running.Project!=f.Id) throw new InvalidOperationException("Lượt này đã kết thúc.");
                    if(p.Get("expectedTurnId").ValueKind!=JsonValueKind.Undefined&&p.Str("expectedTurnId",110)!=running.Turn)
                        throw new InvalidOperationException("Lượt đã thay đổi. Chưa dừng tác vụ mới.");
                    await Writer(id).Request("turn/interrupt",new {threadId=id,turnId=running.Turn});
                    return;
                }
                if (op=="decision")
                {
                    if(!allowed())return;
                    await Decide(p,f,id);
                    send(new {kind="decisionAck",rid,ticket=p.Str("ticket",60),accepted=p.Is("accept")});
                    return;
                }
                var text=p.Str("text",24001).Trim();
                if (text.Length is 0 or >24000 || rid.Length<8) throw new InvalidOperationException("Tin nhắn cần từ 1 đến 24.000 ký tự.");
                if (!Directory.Exists(f.Path)) throw new InvalidOperationException("Không tìm thấy thư mục dự án trên PC.");
                if (sends.Count>2048) foreach (var entry in sends.Where(k=>k.Value<Json.Now-3600000)) sends.TryRemove(entry.Key,out _);
                if (!sends.TryAdd(rid,Json.Now)) throw new InvalidOperationException("Yêu cầu đã được nhận trước đó. Hãy làm mới hội thoại.");
                var input=Attachment.Input(p,text);
                if(p.Is("fork"))throw new InvalidOperationException("Đã bỏ chế độ tạo nhánh. Hãy cập nhật Umi Link trên điện thoại.");
                bool permit()=>allowed()&&Authorized(actor,remote)&&Projects().Contains(f);
                input=await AddMentions(p,text,input,f,permit);
                bool independent=op=="send"&&id!=""&&p.Is("desktop")&&(p.Is("parallel")||p.Is("parallelIfBusy"));
                if(p.Is("parallel")&&!independent)throw new InvalidOperationException("Chọn một hội thoại để gửi song song.");
                if(independent){
                    if(!permit()||!Guid.TryParseExact(rid,"D",out _))throw PermissionRequired();
                    await CheckDesktopThread(id,f);
                    if(p.Is("parallel")||active.ContainsKey(id)||DesktopTurn(id)!=""||desktopCard?.Thread==id||pending.Values.Any(q=>q.Thread==id)){
                        if(!permit()||storage.Current.Paused)throw PermissionRequired();
                        await StartParallel(p,f,id,rid,text,input,actor,remote,()=>permit()&&!storage.Current.Paused&&!changingThreads.ContainsKey(id),send);
                        return;
                    }
                }
                if(direct&&permit()&&!active.ContainsKey(id))
                {
                    if(localWriters.ContainsKey(id)&&!ScheduledWriter(id))throw new InvalidOperationException("Đang trả hội thoại về Codex PC. Hãy gửi lại sau vài giây.");
                    if(op=="steer"&&id=="")throw new InvalidOperationException("Hãy mở hội thoại đang chạy.");
                    if(!Guid.TryParseExact(rid,"D",out _))throw new InvalidOperationException("Mã yêu cầu không hợp lệ.");
                    bool created=id=="";
                    string display=Json.Limit(Regex.Replace(text,@"\s+"," "),84);
                    if(created){
                        var selected=p.Str("model",100);
                        var m=selected==""?models.FirstOrDefault(m=>m.Default)??models.FirstOrDefault():models.FirstOrDefault(m=>m.Id==selected);
                        if(m==null)throw new InvalidOperationException("Chọn lại mô hình để bắt đầu cuộc trò chuyện.");
                        var choice=m.Resolve(p);
                        id=await NewDesktopChat(f,display,m,choice.Effort,choice.Tier,permit);
                    }
                    if(!independent)await CheckDesktopThread(id,f);
                    if(!permit())throw PermissionRequired();
                    send(new {kind="opening",project,thread=id,rid,fresh=created,desktop=true,title=display});
                    var runningTurn=created?"":DesktopTurn(id);
                    var steer=runningTurn!=""&&!ScheduledWriter(id)&&(op=="steer"||p.Is("followUp"));
                    bool queueIfBusy=AllowQueue(p);
                    if(op=="steer"&&!steer&&!queueIfBusy)throw new InvalidOperationException("Lượt vừa kết thúc. Kiểm tra tin trước khi gửi lại.");
                    if(!permit())throw PermissionRequired();
                    if(steer){
                        var acceptedRevision=Volatile.Read(ref revision);
                        bool Accepted()=>!storage.Current.Paused&&Authorized(actor,remote)&&Projects().Contains(f)&&
                            acceptedRevision==Volatile.Read(ref revision)&&scopes.GetValueOrDefault(id)==project&&
                            !changingThreads.ContainsKey(id)&&(queueIfBusy||allowed());
                        var follow=steeringLane.TryRun(id,async()=>{
                            if(!Accepted())return "notSent";
                            try{await CheckDesktopThread(id,f);}catch(Exception){return "notSent";}
                            return await AppendDesktop(id,rid,input,text,runningTurn,Accepted,queueIfBusy,
                                (key,retry)=>{if(Accepted())TrackDirect(id,rid,f,actor,remote,key,runningTurn,input,retry);});
                        })
                            ??throw new InvalidOperationException("Đang xác nhận các tin bổ sung. Hãy thử lại sau vài giây.");
                        send(new {kind="accepted",thread=id,project,rid,desktop=true,queued=false,steering=true});
                        _=FinishSteer(id,rid,project,follow,send);
                    }else{
                        var key=await SubmitManual(id,rid,input,permit);
                        if(key!=""&&Authorized(actor,remote)&&Projects().Contains(f))
                            TrackDirect(id,rid,f,actor,remote,key,"",input,false,op=="send"&&runningTurn==""&&DesktopFirst&&!p.Is("background"));
                        send(new {kind="accepted",thread=id,project,rid,desktop=true,queued=key!="",steering=false});
                    }
                    Broadcast?.Invoke(new {kind="changed",project,thread=id});
                    return;
                }
                // State can still show the Desktop badge while this PC just
                // acquired the original chat for a queued message. A phone
                // follow-up must target this same turn, never start a fork.
                bool managed=ScheduledWriter(id)&&permit()&&(op=="steer"||p.Is("desktop")&&p.Is("followUp"));
                if(!managed&&(p.Is("desktop")||id!=""&&!Own(id)))throw PermissionRequired();
                if (op=="steer"||managed)
                {
                    if (!active.TryGetValue(id,out var running) || running.Project!=project) throw new InvalidOperationException("Lượt này đã kết thúc. Gửi lại thành tin mới.");
                    var got=await Writer(id).Request("turn/steer",new {threadId=id,expectedTurnId=running.Turn,input,clientUserMessageId=rid});
                    if(got.Str("turnId")!=running.Turn)throw new AnswerUnconfirmed();
                    send(new {kind="accepted",thread=id,rid,project,steer=true});
                    return;
                }
                await StartBasic(p,f,id,rid,text,input,allowed,send);
            }
        }
        catch(Exception ex)when(ex is AnswerUnconfirmed||(op is "decision" or "send" or "steer")&&(ex is IOException or TimeoutException)){
            send(new {kind="deliveryState",rid,ticket=p.Str("ticket",60),state="unknown"});
        }
        catch(Exception ex)
        {
            bool writer=ex.Message.Contains("active writer",StringComparison.OrdinalIgnoreCase);
            if(allowed()||tracking!=null)send(new {kind="error",rid,op,thread=id,project,writer,
                message=writer?"Codex PC đang giữ hội thoại. Trên PC, bật Toàn quyền Codex cho điện thoại này để gửi trực tiếp.":Json.ShortError(ex)});
        }
        finally{tracking?.EndRequest();}
    }

    internal sealed record PartView(string Id,string Role,string Text,long Time,string Phase="",string State="",string Label="",string Client="",int Photos=0,string Source="",string Kind="",long? DurationMs=null,int? ExitCode=null,MediaRef[]? Media=null);
    internal static (string Source,string Anchor) HistoryCursor(string cursor)
    {
        if(!cursor.StartsWith("umi.",StringComparison.Ordinal))return(cursor,"");
        var split=cursor.IndexOf('.',4);
        if(split!=28)throw new InvalidOperationException("Trang hội thoại không hợp lệ. Hãy tải lại.");
        return(cursor[(split+1)..],cursor[4..split]);
    }
    private static string Anchor(string id)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)))[..24];
    internal static (PartView[] Rows,string Cursor,bool Cut) History(JsonElement response,string source,string anchor,MediaScope? scope=null)
    {
        var rows=new List<PartView>();
        int budget=115000;
        bool cut=false,skip=anchor!="";
        var next=response.Str("nextCursor",2900);
        foreach (var turn in response.Values("data"))
        {
            var parts=turn.Values("items").Select(x=>Part(x,turn.Num("startedAt")*1000,scope)).OfType<PartView>().ToArray();
            foreach(var part in parts.Reverse())
            {
                if(skip)
                {
                    if(Anchor(part.Id)==anchor)skip=false;
                    continue;
                }
                bool contextual=part.Photos>0||part.Media!=null||part.Kind=="command";
                int cost=part.Text.Length+part.Label.Length+240+(contextual?source.Length:0)+(part.Media?.Length??0)*380;
                if(rows.Count>0&&(budget<cost||rows.Count>=100))
                {
                    next="umi."+Anchor(rows[^1].Id)+"."+source;
                    rows.Reverse();return(rows.ToArray(),next,cut);
                }
                rows.Add(contextual?part with {Source=source}:part);budget-=cost;
            }
        }
        if(skip)throw new InvalidOperationException("Hội thoại đã thay đổi. Hãy tải lại để xem tin cũ.");
        rows.Reverse();return(rows.ToArray(),next,cut);
    }
    private static PartView? Part(JsonElement item,long time,MediaScope? scope=null)
    {
        var id=item.Str("id",200);
        MediaRef[]? media=null;
        if(scope!=null){
            var entries=MediaCatalog.Find(item,scope);
            if(entries.Length>0)media=Array.ConvertAll(entries,e=>e.View);
        }
        var created=item.Num("startedAtMs");
        if(created<=0)created=item.Num("completedAtMs");
        if(created>0)time=created;
        switch(item.Str("type"))
        {
            case "userMessage":
                int count=Attachment.Inline(item).Take(16).Count();
                var text=UserText(string.Join("\n",item.Values("content").Select(c=>c.Str("type") switch
                {
                    "text"=>c.Str("text",104000),
                    "image" or "localImage" when media!=null=>"",
                    "image" when count>0=>"",
                    "image" or "localImage"=>"[Ảnh đính kèm · xem trên PC]",
                    _=>""
                }).Where(s=>s!="")));
                return text.Length>0||count>0||media!=null ? new(id,"user",MediaCatalog.CleanText(Json.Limit(text,104000)),time,Client:item.Str("clientId",80),Photos:count,Media:media) : null;
            case "agentMessage":
                if(item.Get("moderation").Get("display").Str("mode")=="hide")return null;
                var answer=item.Str("text",104000);
                return answer.Length>0||media!=null ? new(id,"assistant",MediaCatalog.CleanText(answer),time,item.Str("phase"),Media:media) : null;
            case "imageGeneration":
            case "imageView":
            case "functionCallOutput":
                return media!=null?new(id,"assistant","",time,Media:media):null;
            case "plan": return new(id,"assistant",MediaCatalog.CleanText(item.Str("text",16000)),time,"plan");
            case "commandExecution":return ActivityView.Summary(item,time);
            case "fileChange":
                var paths=item.Values("changes").Select(c=>ActivityView.Clean(c.Str("path",260))).Where(s=>s!="").ToArray();
                var label=paths.Length==0?"Thay đổi tệp":paths.Length==1?"Sửa "+Path.GetFileName(paths[0]):$"Sửa {paths.Length} tệp";
                return new(id,"tool",string.Join("\n",paths.Take(45)),time,State:item.Str("status",30),Label:label,Kind:"file");
            case "dynamicToolCall":
            case "mcpToolCall":
                var tool=ActivityView.Clean(item.Str("tool",140));
                return new(id,"tool",tool,time,State:item.Str("status",30),Label:"Công cụ · "+tool,Kind:"mcp",
                    DurationMs:item.Get("durationMs").ValueKind==JsonValueKind.Number?item.Num("durationMs"):null,Media:media);
            case "webSearch":
                var query=ActivityView.Clean(item.Str("query",420));
                return new(id,"tool",query,time,State:"completed",Label:query==""?"Tìm trên web":"Tìm · "+Json.Limit(query,120),Kind:"web");
            default: return null;
        }
    }
    private void OnEvent(CodexRpc source,string method,JsonElement p,JsonElement request)
    {
        if(source==rpc&&method is "account/updated" or "skills/changed" or "app/list/updated")composer.Clear();
        if(source==rpc&&method is "account/updated" or "account/rateLimits/updated"){
            if(method=="account/updated"||Json.Now-Interlocked.Read(ref lastLimitEvent)>30000){
                Interlocked.Exchange(ref lastLimitEvent,Json.Now);
                QuotaChanged?.Invoke();
            }
            return;
        }
        var id=p.Str("threadId");
        if (request.ValueKind!=JsonValueKind.Undefined)
        {
            RequestDecision(source,method,p,request.Clone());
            return;
        }
        if (id=="" || !scopes.TryGetValue(id,out var project) || !Projects().Any(f=>f.Id==project)) return;
        switch(method)
        {
            case "serverRequest/resolved":
                foreach(var pair in pending)
                    if(QuestionForms.IsResolved(pair.Value.Request,pair.Value.Thread,p)&&pending.TryRemove(pair.Key,out _))Refresh();
                break;
            case "turn/plan/updated":
                var step=p.Values("plan").FirstOrDefault(row=>row.Str("status")=="inProgress").Str("step",250);
                Broadcast?.Invoke(new {kind="progress",thread=id,project,message=ActivityView.Clean(step)});
                break;
            case "item/mcpToolCall/progress":
                Broadcast?.Invoke(new {kind="progress",thread=id,project,message=ActivityView.Clean(p.Str("message",250))});
                break;
            case "thread/settings/updated":
                var settings=p.Get("threadSettings");
                var selected=settings.Str("model",100);
                if(selected!=""&&settings.Str("effort",40)!="")
                    choices[id]=(selected,settings.Str("effort",40),settings.Str("serviceTier",32));
                break;
            case "turn/started":
                if(localWriters.TryGetValue(id,out var owner)&&owner.Rpc==source&&owner.OpenAfterTurn!=p.Get("turn").Str("id"))
                    owner.OpenAfterTurn="";
                active[id]=new Running(id,p.Get("turn").Str("id"),project,Json.Now); Refresh(); break;
            case "turn/completed":
                mediaDeltas.Complete(id);
                var t=p.Get("turn");
                if (!active.TryGetValue(id,out var run) || run.Turn==t.Str("id")) active.TryRemove(id,out _);
                foreach(var pair in pending.Where(k=>k.Value.Thread==id&&(k.Value.Turn==""||k.Value.Turn==t.Str("id"))))
                    pending.TryRemove(pair.Key,out _);
                var msg=t.Get("error").Str("message",350);
                if(t.Str("status")=="completed"&&msg=="")completions.Finish(project,id,t.Str("id"),Json.Now);
                Refresh();
                Broadcast?.Invoke(new {kind="done",thread=id,project,turn=t.Str("id"),status=t.Str("status"),error=msg==""?"":Json.ShortError(new Exception(msg))});
                break;
            case "item/agentMessage/delta":
                string itemId=p.Str("itemId",180);
                var delta=mediaDeltas.Feed(id,itemId,p.Str("delta",50000));
                if(delta!="")Broadcast?.Invoke(new {kind="delta",thread=id,project,item=itemId,text=delta});
                break;
            case "item/started":
            case "item/completed":
                if(method=="item/completed")mediaDeltas.Complete(id,p.Get("item").Str("id",180));
                var folder=Projects().FirstOrDefault(f=>f.Id==project);
                if(folder==null)break;
                var part=Part(p.Get("item"),Json.Now,new(folder.Path,id,DesktopLibrary.Home));
                if (part!=null && (method=="item/completed" || part.Role is "user" or "tool"))
                {
                    if(part.Role=="tool"&&method=="item/started")part=part with {State="inProgress"};
                    Broadcast?.Invoke(new {kind="part",thread=id,project,part});
                }
                break;
            case "thread/name/updated": Broadcast?.Invoke(new {kind="changed",thread=id,project}); break;
        }
    }
    private void RequestDecision(CodexRpc source,string method,JsonElement p,JsonElement request)
    {
        var id=p.Str("threadId");
        if (method=="item/permissions/requestApproval") { _=source.Reply(request,new {permissions=new {},scope="turn"}); return; }
        if (method=="mcpServer/elicitation/request") { _=source.Reply(request,new {action="decline",content=(string?)null}); return; }
        if (!scopes.TryGetValue(id,out var project) || !Projects().Any(f=>f.Id==project))
        { _=source.Deny(request); return; }
        string type=method switch
        {
            "item/commandExecution/requestApproval"=>"command",
            "item/fileChange/requestApproval"=>"file",
            "item/tool/requestUserInput"=>"question",
            _=>""
        };
        if(type=="") { _=source.Deny(request); return; }
        var f=Project(project);
        var card=QuestionForms.Card(p,project,type,f.Write) with {Title=threadTitles.GetValueOrDefault(id,"")};
        pending[card.Ticket]=new(source,request,id,project,p.Str("turnId",110),card);
        Refresh(); Notice?.Invoke("Codex đang chờ bạn phản hồi.");
    }
    private async Task Decide(JsonElement p, Folder f,string id)
    {
        var ticket=p.Str("ticket",60);
        if(!pending.TryGetValue(ticket,out var item) || item.Thread!=id || item.Project!=f.Id)
            throw new InvalidOperationException("Yêu cầu này đã được xử lý.");
        var result=QuestionForms.Result(p,item.Card,f.Write);
        if(!pending.TryRemove(ticket,out _))throw new InvalidOperationException("Yêu cầu đã được trả lời.");
        try { await item.Source.Reply(item.Request,result); }
        catch
        {
            if(item.Source.Alive&&active.ContainsKey(id))pending.TryAdd(ticket,item);
            throw;
        }
        finally {Refresh();}
    }
    public void Dispose()
    {
        stopQuestions.Cancel();historyFeed.Dispose();rpc.Dispose();
        foreach(var (id,writer) in localWriters){CloseWriter(id,writer.Rpc,false);writer.Rpc.Dispose();}
    }
}
