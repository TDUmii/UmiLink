using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace UmiLink;

// The Desktop app owns a different app-server connection. Invoke only the
// native Steer action on the matching queued message in its verified window.
// Never edit the desktop composer, send keystrokes, or invoke Send/Stop.
internal static class DesktopSteering
{
    private static string Plain(string s)=>Regex.Replace(s.Replace("\u200b","").Trim(),@"\s+"," ");
    private static bool IsSteer(string value)=>Plain(value) is "Chuyển hướng" or "Steer";
    private static bool IsMenu(string value)=>Plain(value) is "Hành động với tin nhắn trong hàng đợi" or "Queued message actions" or "Actions for queued message";
    private static bool Usable(AutomationElement e)=>e.Current.IsEnabled&&!e.Current.IsOffscreen;
    internal static bool Preview(string label,string text)
    {
        label=Plain(label);text=Plain(text);
        if(text=="")return false;
        var match=Regex.Match(label,@"^(?:Xem trước tin nhắn thứ \d+ trong hàng đợi|Sắp xếp lại tin nhắn đang chờ ở vị trí \d+|Preview queued message (?:at position )?\d+|Reorder queued message at position \d+):\s*(.+)$",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(!match.Success)return false;
        var shown=match.Groups[1].Value;
        if(shown==text)return true;
        if(shown.EndsWith('…')||shown.EndsWith("...",StringComparison.Ordinal)){
            var prefix=shown.TrimEnd('…','.').TrimEnd();
            return prefix.Length>=24&&text.StartsWith(prefix,StringComparison.Ordinal);
        }
        return false;
    }
    private static readonly Condition ButtonsAndGroups=new OrCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Group),
        new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
    private static readonly Condition Editable=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit);
    private static readonly Condition ButtonCondition=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button);
    private static AutomationElement[] Buttons(AutomationElement root)=>root.FindAll(TreeScope.Descendants,
        ButtonCondition).Cast<AutomationElement>().Where(Usable).ToArray();
    private static Condition Names(params string[] names)=>new OrCondition(names.Select(name=>
        new PropertyCondition(AutomationElement.NameProperty,name)).ToArray());
    private static readonly Condition Stops=new AndCondition(ButtonCondition,Names("Ngừng","Stop","Stop generating","Dừng"));
    private static readonly Condition Actions=new AndCondition(ButtonCondition,Names("Chuyển hướng","Steer","Hành động với tin nhắn trong hàng đợi",
        "Queued message actions","Actions for queued message"));
    internal static bool SameRow(System.Windows.Rect preview,System.Windows.Rect action)
    {
        if(preview.IsEmpty||action.IsEmpty||preview.Width<=0||action.Width<=0||preview.Height<=0||action.Height<=0||
           !double.IsFinite(preview.Top+preview.Bottom+action.Top+action.Bottom))return false;
        double overlap=Math.Min(preview.Bottom,action.Bottom)-Math.Max(preview.Top,action.Top);
        return overlap>=Math.Min(preview.Height,action.Height)*0.5 &&
            Math.Abs((preview.Top+preview.Bottom)-(action.Top+action.Bottom))<=Math.Max(preview.Height,action.Height);
    }
    private static AutomationElement? Match(AutomationElement doc,AutomationElement anchor,AutomationElement action,string text)
    {
        if(!Usable(anchor)||!Usable(action)||!Preview(anchor.Current.Name,text))return null;
        // In newer Desktop versions the preview is a named group. Its
        // control-view parent also contains the editor. The raw action row
        // still scopes one preview, one button and an optional actions menu.
        var walk=TreeWalker.RawViewWalker;
        var parent=walk.GetParent(action);
        for(int i=0;i<5&&parent!=null&&parent.Current.ControlType!=ControlType.Document;i++,parent=walk.GetParent(parent)){
            if(parent.FindFirst(TreeScope.Descendants,Editable)!=null)break;
            var buttons=Buttons(parent);
            if(buttons.Length>10)break;
            if(buttons.Count(b=>IsSteer(b.Current.Name))>1||buttons.Count(b=>IsMenu(b.Current.Name))>1)break;
            if(parent.FindAll(TreeScope.Descendants,ButtonsAndGroups).Cast<AutomationElement>()
                .Any(e=>Automation.Compare(e,anchor)))return action;
            if(anchor.Current.ControlType!=ControlType.Group||!SameRow(anchor.Current.BoundingRectangle,action.Current.BoundingRectangle))continue;
            var textNodes=parent.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text))
                .Cast<AutomationElement>().Where(Usable).ToArray();
            if(buttons.Count(b=>IsMenu(b.Current.Name))!=1||textNodes.Count(t=>Plain(t.Current.Name)==Plain(text))!=1)continue;
            if(Plain(doc.Current.Name)!=""&&Usable(anchor)&&Usable(action))return action;
        }
        return null;
    }
    internal static AutomationElement? Find(AutomationElement root,string title,string text,bool verifiedActiveTurn=false)
    {
        if(string.IsNullOrWhiteSpace(title)||string.IsNullOrWhiteSpace(text))return null;
        var docs=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document))
            .Cast<AutomationElement>().Where(e=>!e.Current.IsOffscreen&&Plain(e.Current.Name)==Plain(title)).Take(2).ToArray();
        if(docs.Length!=1)return null;
        var doc=docs[0];
        bool stop=doc.FindAll(TreeScope.Descendants,Stops).Cast<AutomationElement>().Any(Usable);
        if(!stop&&!verifiedActiveTurn)return null;
        var anchors=doc.FindAll(TreeScope.Descendants,ButtonsAndGroups).Cast<AutomationElement>()
            .Where(e=>Preview(e.Current.Name,text)&&Usable(e)).Take(2).ToArray();
        if(anchors.Length!=1||!Usable(doc)||Plain(doc.Current.Name)!=Plain(title))return null;
        // Multiple follow-ups can be visible. Never pair an anchor with a
        // button from a different row, or choose between identical previews.
        var matches=doc.FindAll(TreeScope.Descendants,Actions).Cast<AutomationElement>().Where(Usable)
            .Where(action=>Match(doc,anchors[0],action,text)!=null).Take(3).ToArray();
        var direct=matches.Where(e=>IsSteer(e.Current.Name)).ToArray();
        var menus=matches.Where(e=>IsMenu(e.Current.Name)).ToArray();
        if(direct.Length>1||menus.Length>1||direct.Length+menus.Length==0)return null;
        if(!stop&&(direct.Length!=1||menus.Length!=1))return null;
        return direct.FirstOrDefault()??menus.Single();
    }
    private static bool Invoke(AutomationElement control,Func<bool> allowed)
    {
        if(!Usable(control)||!control.TryGetCurrentPattern(InvokePattern.Pattern,out var pattern)||!allowed())return false;
        ((InvokePattern)pattern).Invoke();
        return true;
    }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct InputTime { public uint Size;public uint Time; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref InputTime info);
    private static uint? LastInput()
    {
        var input=new InputTime{Size=(uint)System.Runtime.InteropServices.Marshal.SizeOf<InputTime>()};
        return GetLastInputInfo(ref input)?input.Time:null;
    }
    internal static bool EmptyDraft(string value)=>value.Length<64&&value.All(c=>char.IsWhiteSpace(c)||c is '\u200b' or '\ufeff');
    // Chromium can expose its *empty* contenteditable as one object marker
    // through TextPattern. Real mentions and attachments can use the same
    // marker. Only accept it with an independent, writable empty value and
    // a verified ProseMirror editor with no embedded content.
    internal static bool EmptyPlaceholder(string text,string? value,bool writable,bool hasContent)
        =>text=="\ufffc"&&writable&&!hasContent&&value!=null&&EmptyDraft(value);
    private static bool Blank(AutomationElement editor)
    {
        if(editor.Current.IsPassword||!editor.TryGetCurrentPattern(TextPattern.Pattern,out var raw))return false;
        var range=((TextPattern)raw).DocumentRange;
        var text=range.GetText(64);
        if(EmptyDraft(text))return true;
        if(text!="\ufffc"||editor.Current.ClassName!="ProseMirror"||
            !editor.TryGetCurrentPattern(ValuePattern.Pattern,out var val))return false;
        var value=((ValuePattern)val).Current;
        bool content=TreeWalker.RawViewWalker.GetFirstChild(editor)!=null||
            range.GetChildren().Any(c=>!Automation.Compare(c,editor));
        return EmptyPlaceholder(text,value.Value,!value.IsReadOnly,content);
    }
    internal static bool Idle(uint now,uint? last)=>last.HasValue&&unchecked(now-last.Value)>=2400;
    internal static bool InputIdle()=>Idle(unchecked((uint)Environment.TickCount),LastInput());
    internal static bool BlankEditor(AutomationElement doc)
    {
        var editors=doc.FindAll(TreeScope.Descendants,Editable).Cast<AutomationElement>().Where(Usable).Take(3).ToArray();
        if(editors.Length is 0 or >2)return false;
        // Pending question + composer. Never confuse a search field, an
        // open queue editor, or an unsubmitted answer with a blank composer.
        if(editors.Length==2){
            var form=DesktopQuestions.Find(doc);
            if(form==null||!editors.Any(e=>Automation.Compare(e,form.Input))||
                editors.Any(e=>e.Current.ClassName!="ProseMirror"))return false;
        }
        return editors.All(Blank);
    }
    internal static bool CanSteer(AutomationElement root)
    {
        var docs=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document))
            .Cast<AutomationElement>().Where(Usable).Take(2).ToArray();
        return docs.Length==1&&BlankEditor(docs[0])&&
            !docs[0].FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Menu))
                .Cast<AutomationElement>().Any(Usable);
    }
    internal static bool Apply(string title,string text,Func<bool> allowed,Func<bool>? reserve,bool confirmed)
    {
        using var window=CodexWindow.Find();
        return window!=null&&ApplyTo(window,title,text,allowed,reserve,confirmed);
    }
    internal static bool ApplyTo(CodexWindow window,string title,string text,Func<bool> allowed,Func<bool>? reserve=null,bool confirmed=false,
        Func<bool>? idle=null)
    {
        // InvokePattern may activate its top-level HWND. Automatic delivery
        // requires foreground. A user-confirmed tap may use a direct button.
        bool Accessible()=>window.Foreground||confirmed&&window.Valid&&CodexWindow.CanPress(window.Hwnd);
        idle??=InputIdle;
        bool Current()=>allowed()&&Accessible()&&idle();
        if(!Current())return false;
        bool Commit()=>Current()&&(reserve==null||reserve());
        AutomationElement root;
        AutomationElement? button;
        try{
            root=AutomationElement.FromHandle(window.Hwnd);
            button=CanSteer(root)?Find(root,title,text,verifiedActiveTurn:true):null;
        }catch(Exception e)when(e is ElementNotAvailableException or System.Runtime.InteropServices.COMException){
            // Desktop may replace the document during a route change. No
            // action has been invoked yet, so it is safe to inspect it again.
            return false;
        }
        if(button==null||!Current())return false;
        if(IsSteer(button.Current.Name))return Invoke(button,Commit);
        if(!window.Foreground||!IsMenu(button.Current.Name)||!Invoke(button,()=>window.Foreground&&Commit()))return false;
        for(int i=0;i<8;i++){
            Thread.Sleep(65);
            if(!window.Foreground||!Current())return false;
            var items=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem))
                .Cast<AutomationElement>().Where(e=>Usable(e)&&IsSteer(e.Current.Name)).Take(2).ToArray();
            if(items.Length==1&&Find(root,title,text)!=null)return Invoke(items[0],()=>window.Foreground&&Current());
        }
        return false;
    }
}

internal sealed partial class CodexEngine
{
    // The optional integration fixture supplies a recorder instead of touching
    // the operator's real Desktop. The production delegate always verifies it.
    internal Func<string,string,Func<bool>,Func<bool>?,bool,bool> SteerOnDesktop {get;init;}=DesktopSteering.Apply;
    internal static string ReceiptTurn(JsonElement history,string client)
    {
        if(!Guid.TryParseExact(client,"D",out _))return "";
        foreach(var row in history.Values("data"))
            if(row.Values("items").Any(item=>item.Str("type")=="userMessage"&&item.Str("clientId",80)==client))return row.Str("id",110);
        return "";
    }
    private async Task<string> Receipt(string id,string client)
    {
        var history=await rpc.Request("thread/turns/list",new{threadId=id,limit=4,itemsView="full",sortDirection="desc"},12);
        return ReceiptTurn(history,client);
    }
    private async Task FinishSteer(string id,string rid,string project,Task<string> pendingInput,Func<bool> permit,Action<object> send)
    {
        try{
            var result=await pendingInput;
            if(permit())send(new{kind="steerResult",thread=id,project,rid,result});
            Broadcast?.Invoke(new{kind="changed",project,thread=id});
        }catch(Exception){/* A disconnected peer can confirm from history on reconnect. */}
    }
    internal static bool AllowQueue(JsonElement p)=>p.Is("queueIfBusy")&&p.Is("followUp")&&p.Is("desktop");
    private bool OriginalTurn(QueuedInputs.Entry entry,string title)
    {
        var row=entry.Row;
        return title!=""&&row.ExpectedTurn!=""&&Live(entry)&&!localWriters.ContainsKey(row.Thread)&&
            DesktopTurn(row.Thread)==row.ExpectedTurn&&threadTitles.GetValueOrDefault(row.Thread)==title&&
            threadTitles.Count(t=>t.Value==title)==1;
    }

    // Explicit action on a receipt already present on this PC. The phone
    // cannot supply text, a native ID, an arbitrary button or a window handle.
    private async Task SteerExisting(JsonElement p,string actor,bool remote,Func<bool> allowed,Action<object> send)
    {
        string id=p.Str("thread",110),project=p.Str("project",40),client=p.Str("client",90),rid=p.Str("rid",80);
        if(!p.Is("confirmed")||!Guid.TryParseExact(rid,"D",out _)||!Guid.TryParseExact(client,"D",out _)||
            !Authorized(actor,remote)||trackedInputs.Find(client) is not {CanSteer:true} entry||
            entry.Row.Thread!=id||entry.Row.Project!=project||entry.Row.Owner!=actor||!Live(entry))
            throw new InvalidOperationException("Tin này đã thay đổi hoặc không còn chờ. Hãy xem lại trong chat.");
        var title=threadTitles.GetValueOrDefault(id,"");
        bool Current()=>allowed()&&Authorized(actor,remote)&&OriginalTurn(entry,title);
        var task=steeringLane.TryRun(id,async()=>{
            if(!Current()||!entry.CanSteer)return "review";
            await CheckDesktopThread(id,Project(project));
            bool invoked=false;
            var fresh=await rpc.Request("thread/queue/list",new{threadId=id,limit=100},6);
            if(LiveHead(id,fresh)!=entry.Row)return "review";
            if(!await desktopInput.WaitAsync(0,stopQuestions.Token))return "queued";
            try{
                if(!Current()||!entry.CanSteer)return "review";
                var text=fresh.Values("data").First().Values("input").First().Str("text",24001);
                invoked=SteerOnDesktop(title,text,Current,entry.Reserve,true);
            }finally{desktopInput.Release();}
            if(!invoked)return entry.CanSteer?"queued":"review";
            for(int n=0;n<8&&allowed();n++){
                await Task.Delay(230,stopQuestions.Token);
                if(!Authorized(actor,remote))return "review";
                if((await QueueState(id)).Any(q=>q.Client==client))continue;
                string turn=await Receipt(id,client);
                if(turn!="")return turn==entry.Row.ExpectedTurn?"steered":"accepted";
            }
            return "review";
        })??throw new InvalidOperationException("Đang kiểm tra tin chờ. Hãy thử lại sau vài giây.");
        var result=await task;
        if(allowed()&&Authorized(actor,remote))send(new{kind="queuedSteerResult",thread=id,project,rid,client,result});
        SignalQueue();
    }
    // A question, a busy keyboard or a slow Desktop render can outlast the
    // first check. Reinspect the original submission, never queue it again.
    private void TrySteerHead(string id,JsonElement queue)
    {
        string client=queue.Values("data").FirstOrDefault().Str("clientUserMessageId",100);
        if(steeringLane.Busy(id)||trackedInputs.Find(client) is not {CanSteer:true} entry||
            entry.Row.Thread!=id||localWriters.ContainsKey(id)||!Live(entry))return;
        string title=threadTitles.GetValueOrDefault(id,"");
        bool Current()=>OriginalTurn(entry,title);
        if(!Current()||LiveHead(id,queue)!=entry.Row)return;
        _=steeringLane.TryRun(id,async()=>{
            if(!entry.CanSteer||!Current())return "queued";
            var fresh=await rpc.Request("thread/queue/list",new{threadId=id,limit=100},6);
            if(LiveHead(id,fresh)!=entry.Row||!await desktopInput.WaitAsync(0,stopQuestions.Token))return "queued";
            try{
                var text=fresh.Values("data").First().Values("input").First().Str("text",24001);
                if(entry.CanSteer&&Current()&&SteerOnDesktop(title,text,Current,entry.Reserve,false))
                    Broadcast?.Invoke(new{kind="changed",thread=id,project=entry.Row.Project});
            }finally{desktopInput.Release();}
            return "queued";
        });
    }
    private async Task<string> AppendDesktop(string id,string client,object[] input,string text,string turn,Func<bool> allowed,bool queueIfBusy,Action<string,bool> observe)
    {
        string title=threadTitles.GetValueOrDefault(id,"");
        bool Valid()=>!stopQuestions.IsCancellationRequested&&allowed()&&!storage.Current.Paused;
        bool Current()=>Valid()&&DesktopTurn(id)==turn&&turn!=""&&threadTitles.GetValueOrDefault(id)==title&&
            threadTitles.Count(t=>t.Value==title)==1;
        bool specific=title!=""&&threadTitles.Count(x=>x.Value==title)==1;
        bool eligible=specific&&Current();
        if(!eligible&&!queueIfBusy)return "notSent";
        if(!Valid())return "notSent";
        // Current clients allow a queue. Verify the exact ID and content
        // after adding it; a second, earlier list cannot make that safer.
        if(!queueIfBusy)try{
            var existing=await rpc.Request("thread/queue/list",new{threadId=id,limit=1},6);
            if(existing.Get("data").ValueKind!=JsonValueKind.Array)return "notSent";
            eligible=eligible&&!existing.Values("data").Any()&&Current();
        }catch(Exception){return "notSent";}
        if(!Valid()||!eligible&&!queueIfBusy)return "notSent";
        string queuedId;
        try{queuedId=await EnqueueDesktop(id,client,input);}
        catch(Exception){
            // Do not add again when an acknowledgement may have been lost.
            try{
                var list=await rpc.Request("thread/queue/list",new{threadId=id,limit=100},7);
                queuedId=QueuedInputs.Recover(list,client,input);
                if(queuedId=="")throw new IOException();
            }catch(Exception){
                try{var found=await Receipt(id,client);if(found!="")return found==turn?"steered":"accepted";}
                catch(Exception){}
                return "review";
            }
        }
        if(!eligible&&queueIfBusy){observe(queuedId,true);return "queued";}
        bool attempted=false,invoked=false;
        bool Reserve(){if(invoked)return false;invoked=true;return true;}
        try{
            // One fast check for current clients. Further checks happen off
            // this lane, so a pending question never stalls the next send.
            string digest=QueuedInputs.Fingerprint(JsonSerializer.SerializeToElement(input,Json.Options));
            for(int i=0;i<(queueIfBusy?1:6)&&!invoked&&Current();i++){
                var list=await rpc.Request("thread/queue/list",new{threadId=id,limit=2},6);
                var rows=list.Values("data").ToArray();
                if(rows.Length!=1||rows[0].Str("id",161)!=queuedId||rows[0].Str("clientUserMessageId",100)!=client||
                    digest==""||QueuedInputs.Fingerprint(rows[0].Get("input"))!=digest||
                    list.Get("nextCursor").ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null))break;
                if(await desktopInput.WaitAsync(0,stopQuestions.Token)){
                    try{attempted=SteerOnDesktop(title,text,Current,Reserve,false);}
                    finally{desktopInput.Release();}
                }
                if(queueIfBusy&&!attempted&&!invoked){observe(queuedId,true);return "queued";}
                if(attempted||queueIfBusy||invoked)break;
                await Task.Delay(i<2?150:300,stopQuestions.Token);
            }
            if(attempted)for(int i=0;i<12;i++){
                await Task.Delay(200,stopQuestions.Token);
                if(!(await QueueState(id)).Any(q=>q.Client==client))break;
            }
        }catch(Exception){/* Reconcile the exact queued submission even if the window closed. */}
        try{
            var left=await rpc.Request("thread/queue/list",new{threadId=id,limit=100},7);
            if(left.Values("data").Any(q=>q.Str("id")==queuedId&&q.Str("clientUserMessageId")==client)){
                // A normal phone follow-up may stay on the original PC chat.
                // Legacy clients that explicitly require steering still withdraw.
                if(queueIfBusy){observe(queuedId,!invoked);return "queued";}
                var removed=await rpc.Request("thread/queue/delete",new{threadId=id,queuedSubmissionId=queuedId},7);
                if(removed.Is("deleted"))return "withdrawn";
            }
            for(int n=0;n<4;n++){
                var found=await Receipt(id,client);
                if(found!="")return found==turn?"steered":"accepted";
                await Task.Delay(380,stopQuestions.Token);
            }
        }catch(Exception){}
        return "review";
    }
}
