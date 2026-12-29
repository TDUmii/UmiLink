using System.Diagnostics;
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
        var candidates=doc.FindAll(TreeScope.Descendants,Actions).Cast<AutomationElement>().Where(Usable).ToArray();
        var direct=candidates.Where(e=>IsSteer(e.Current.Name)).ToArray();
        var menus=candidates.Where(e=>IsMenu(e.Current.Name)).ToArray();
        if(direct.Length>1||menus.Length>1||direct.Length+menus.Length==0)return null;
        // Desktop may render the queue before the composer changes from
        // Send to Stop. Only the complete active queue row is eligible then.
        if(!stop&&(direct.Length!=1||menus.Length!=1))return null;
        var action=direct.FirstOrDefault()??menus.Single();
        var anchors=doc.FindAll(TreeScope.Descendants,ButtonsAndGroups).Cast<AutomationElement>()
            .Where(e=>Preview(e.Current.Name,text)&&Usable(e)).Take(2).ToArray();
        if(anchors.Length!=1||!Usable(doc)||Plain(doc.Current.Name)!=Plain(title))return null;
        return Match(doc,anchors[0],action,text);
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
    internal static bool Idle(uint now,uint? last)=>last.HasValue&&unchecked(now-last.Value)>=2400;
    private static AutomationElement? Document(CodexWindow window)
    {
        if(!window.Valid||window.Minimized)return null;
        var docs=AutomationElement.FromHandle(window.Hwnd).FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document)).Cast<AutomationElement>().Where(Usable).Take(2).ToArray();
        return docs.Length==1?docs[0]:null;
    }
    private static bool BlankEditor(AutomationElement doc)
    {
        var editors=doc.FindAll(TreeScope.Descendants,Editable).Cast<AutomationElement>().Where(Usable).Take(2).ToArray();
        if(editors.Length!=1||!editors[0].TryGetCurrentPattern(TextPattern.Pattern,out var text))return false;
        return EmptyDraft(((TextPattern)text).DocumentRange.GetText(64));
    }
    internal static bool CanNavigate(AutomationElement root)
    {
        if(!Idle(unchecked((uint)Environment.TickCount),LastInput()))return false;
        var docs=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document))
            .Cast<AutomationElement>().Where(Usable).Take(2).ToArray();
        return docs.Length==1&&BlankEditor(docs[0])&&
            !docs[0].FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Menu))
                .Cast<AutomationElement>().Any(Usable);
    }
    internal static bool CanReveal()
    {
        try{
            using var window=CodexWindow.Find();
            return window==null||window.Minimized||window.Valid&&CanNavigate(AutomationElement.FromHandle(window.Hwnd));
        }catch(Exception){return false;}
    }
    // A link to the current route can be a no-op in Desktop. When idle and
    // strictly on the verified, draft-free chat, revisit it through the empty
    // composer. No thread/start, input, keystrokes, clicks or Send/Stop calls.
    internal static bool RefreshQueue(string id,string title,Func<bool> current)
    {
        if(!Guid.TryParseExact(id,"D",out _)||string.IsNullOrWhiteSpace(title)||!current())return false;
        using var window=CodexWindow.Find();
        var last=LastInput();
        if(window==null||!Idle(unchecked((uint)Environment.TickCount),last))return false;
        var doc=Document(window);
        if(doc==null||Plain(doc.Current.Name)!=Plain(title)||!BlankEditor(doc)||
            !doc.FindAll(TreeScope.Descendants,Stops).Cast<AutomationElement>().Any(Usable)||
            doc.FindAll(TreeScope.Descendants,Actions).Cast<AutomationElement>().Any(Usable)||
            doc.FindAll(TreeScope.Descendants,new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Menu),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Window))).Cast<AutomationElement>().Any(Usable)
            ||LastInput()!=last||!current()||Plain(doc.Current.Name)!=Plain(title))return false;
        Process.Start(new ProcessStartInfo("codex://new"){UseShellExecute=true});
        for(int i=0;i<24;i++){
            Thread.Sleep(70);
            if(LastInput()!=last||!window.Valid||window.Minimized)return false;
            try{
                var next=Document(window);
                if(next==null)continue;
                string page=Plain(next.Current.Name);
                if(page==""||page==Plain(title))continue;
                if(page is not ("ChatGPT" or "Codex"))return false;
                if(!BlankEditor(next)&&i<14)continue;
                if(LastInput()!=last||!window.Valid||Plain(next.Current.Name)!=page)return false;
                // Restore the original route even if the turn completed in transit.
                Process.Start(new ProcessStartInfo("codex://threads/"+id){UseShellExecute=true});
                return true;
            }catch(Exception e)when(e is ElementNotAvailableException or System.Runtime.InteropServices.COMException){}
        }
        return false;
    }
    internal static bool Apply(string title,string text,Func<bool> allowed)
    {
        using var window=CodexWindow.Find();
        if(window==null||!window.Valid||window.Minimized||!allowed())return false;
        AutomationElement root;
        AutomationElement? button;
        try{
            root=AutomationElement.FromHandle(window.Hwnd);
            button=Find(root,title,text,verifiedActiveTurn:true);
        }catch(Exception e)when(e is ElementNotAvailableException or System.Runtime.InteropServices.COMException){
            // Desktop may replace the document during a route change. No
            // action has been invoked yet, so it is safe to inspect it again.
            return false;
        }
        if(button==null||!window.Valid||!allowed())return false;
        if(IsSteer(button.Current.Name))return Invoke(button,allowed);
        if(!IsMenu(button.Current.Name)||!Invoke(button,allowed))return false;
        for(int i=0;i<8;i++){
            Thread.Sleep(65);
            if(!window.Valid||!allowed())return false;
            var items=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem))
                .Cast<AutomationElement>().Where(e=>Usable(e)&&IsSteer(e.Current.Name)).Take(2).ToArray();
            if(items.Length==1&&Find(root,title,text)!=null)return Invoke(items[0],allowed);
        }
        return false;
    }
}

internal sealed partial class CodexEngine
{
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
    private async Task FinishSteer(string id,string rid,string project,Task<string> pendingInput,Func<bool> permit,Action<object> send,string actor,bool remote)
    {
        try{
            var result=await pendingInput;
            if(result=="queued")_=EnsureDesktopOpen(id,rid,actor,remote,false);
            if(permit())send(new{kind="steerResult",thread=id,project,rid,result});
            Broadcast?.Invoke(new{kind="changed",project,thread=id});
        }catch(Exception){/* A disconnected peer can confirm from history on reconnect. */}
    }
    internal static bool AllowQueue(JsonElement p)=>p.Is("queueIfBusy")&&p.Is("followUp")&&p.Is("desktop");
    private async Task<string> AppendDesktop(string id,string client,object[] input,string text,string turn,Func<bool> allowed,bool queueIfBusy=false)
    {
        string title=threadTitles.GetValueOrDefault(id,"");
        bool Valid()=>!stopQuestions.IsCancellationRequested&&allowed()&&!storage.Current.Paused;
        bool Current()=>Valid()&&DesktopTurn(id)==turn&&turn!="";
        bool specific=title!=""&&threadTitles.Count(x=>x.Value==title)==1;
        bool eligible=specific&&Current();
        if(!eligible&&!queueIfBusy)return "notSent";
        if(!Valid())return "notSent";
        try{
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
                queuedId=list.Values("data").Single(q=>q.Str("clientUserMessageId")==client).Str("id",160);
                if(queuedId=="")return "review";
            }catch(Exception){
                try{var found=await Receipt(id,client);if(found!="")return found==turn?"steered":"accepted";}
                catch(Exception){}
                return "review";
            }
        }
        if(!eligible&&queueIfBusy)return "queued";
        bool attempted=false;
        try{
            await desktopInput.WaitAsync(stopQuestions.Token);
            try{
                for(int i=0;i<11&&Current();i++){
                    var list=await rpc.Request("thread/queue/list",new{threadId=id,limit=2},6);
                    var rows=list.Values("data").ToArray();
                    if(rows.Length!=1||rows[0].Str("id")!=queuedId||rows[0].Str("clientUserMessageId")!=client)break;
                    if(await Task.Run(()=>DesktopSteering.Apply(title,text,Current))){attempted=true;break;}
                    if(i==1&&Guid.TryParseExact(id,"D",out _)&&DesktopSteering.CanReveal()&&Current())
                        Process.Start(new ProcessStartInfo("codex://threads/"+id){UseShellExecute=true});
                    if(i==4&&Current())await Task.Run(()=>DesktopSteering.RefreshQueue(id,title,Current));
                    await Task.Delay(i<2?150:300,stopQuestions.Token);
                }
            }finally{desktopInput.Release();}
            if(attempted)for(int i=0;i<12;i++){
                await Task.Delay(200,stopQuestions.Token);
                if(!(await QueueState(id)).Any(q=>q.Client==client))break;
            }
        }catch(Exception){/* Reconcile the exact queued submission even if the window closed. */}
        try{
            var left=await rpc.Request("thread/queue/list",new{threadId=id,limit=100},7);
            if(left.Values("data").Any(q=>q.Str("id")==queuedId&&q.Str("clientUserMessageId")==client)){
                // A normal phone follow-up may stay on the original PC chat.
                // Timed sends and legacy clients retain their original contract.
                if(queueIfBusy)return "queued";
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
