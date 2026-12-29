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
    private static AutomationElement[] Buttons(AutomationElement root)=>root.FindAll(TreeScope.Descendants,
        new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)).Cast<AutomationElement>().Where(Usable).ToArray();
    internal static AutomationElement? Find(AutomationElement root,string title,string text)
    {
        var docs=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document))
            .Cast<AutomationElement>().Where(e=>!e.Current.IsOffscreen&&Plain(e.Current.Name)==Plain(title)).Take(2).ToArray();
        if(docs.Length!=1||string.IsNullOrWhiteSpace(title))return null;
        var doc=docs[0];var buttons=Buttons(doc);
        var matches=buttons.Where(e=>Preview(e.Current.Name,text)).ToArray();
        if(matches.Length<1||!buttons.Any(e=>Plain(e.Current.Name) is "Ngừng" or "Stop" or "Stop generating" or "Dừng"))return null;
        var walk=TreeWalker.ControlViewWalker;
        foreach(var anchor in matches){
            var parent=walk.GetParent(anchor);
            for(int i=0;i<5&&parent!=null&&parent.Current.ControlType!=ControlType.Document;i++,parent=walk.GetParent(parent)){
                var actions=Buttons(parent);
                if(actions.Length>10||actions.Any(e=>e.Current.Name.Contains("ProseMirror",StringComparison.Ordinal)))break;
                if(parent.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit))!=null)break;
                var direct=actions.Where(e=>IsSteer(e.Current.Name)).ToArray();
                if(direct.Length==1)return direct[0];
                var menu=actions.Where(e=>IsMenu(e.Current.Name)).ToArray();
                if(menu.Length==1)return menu[0];
            }
        }
        return null;
    }
    private static bool Invoke(AutomationElement control,Func<bool> allowed)
    {
        if(!Usable(control)||!control.TryGetCurrentPattern(InvokePattern.Pattern,out var pattern)||!allowed())return false;
        ((InvokePattern)pattern).Invoke();
        return true;
    }
    internal static bool Apply(string title,string text,Func<bool> allowed)
    {
        using var window=CodexWindow.Find();
        if(window==null||!window.Valid||window.Minimized||!allowed())return false;
        var root=AutomationElement.FromHandle(window.Hwnd);
        var button=Find(root,title,text);
        if(button==null||!window.Valid)return false;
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
    private async Task FinishSteer(string id,string rid,string project,Task<string> pendingInput,Func<bool> permit,Action<object> send)
    {
        try{
            var result=await pendingInput;
            if(permit())send(new{kind="steerResult",thread=id,project,rid,result});
            Broadcast?.Invoke(new{kind="changed",project,thread=id});
        }catch(Exception){/* A disconnected peer can confirm from history on reconnect. */}
    }
    private async Task<string> AppendDesktop(string id,string client,object[] input,string text,string turn,Func<bool> allowed)
    {
        string title=threadTitles.GetValueOrDefault(id,"");
        bool Current()=>!stopQuestions.IsCancellationRequested&&allowed()&&DesktopTurn(id)==turn&&turn!="";
        if(title==""||threadTitles.Count(x=>x.Value==title)!=1||!Current())return "notSent";
        try{
            var existing=await rpc.Request("thread/queue/list",new{threadId=id,limit=1},6);
            if(existing.Get("data").ValueKind!=JsonValueKind.Array||existing.Values("data").Any()||!Current())return "notSent";
        }catch(Exception){return "notSent";}
        string queuedId;
        try{queuedId=await EnqueueDesktop(id,client,input);}
        catch(Exception){
            // The acknowledgement may have been lost after the server added
            // the message. Reconcile by our client ID, never by the text.
            try{
                var list=await rpc.Request("thread/queue/list",new{threadId=id,limit=100},7);
                queuedId=list.Values("data").Single(q=>q.Str("clientUserMessageId")==client).Str("id",160);
                if(queuedId=="")return "review";
            }catch(Exception){return "review";}
        }
        bool attempted=false;
        try{
            await desktopInput.WaitAsync(stopQuestions.Token);
            try{
                for(int i=0;i<10&&Current();i++){
                    var list=await rpc.Request("thread/queue/list",new{threadId=id,limit=2},6);
                    var rows=list.Values("data").ToArray();
                    if(rows.Length!=1||rows[0].Str("id")!=queuedId||rows[0].Str("clientUserMessageId")!=client)break;
                    if(i==1&&Guid.TryParseExact(id,"D",out _)&&Current())
                        Process.Start(new ProcessStartInfo("codex://threads/"+id){UseShellExecute=true});
                    if(await Task.Run(()=>DesktopSteering.Apply(title,text,Current))){attempted=true;break;}
                    await Task.Delay(i<2?170:320,stopQuestions.Token);
                }
            }finally{desktopInput.Release();}
            if(attempted)for(int i=0;i<12;i++){
                await Task.Delay(200,stopQuestions.Token);
                if(!(await QueueState(id)).Any(q=>q.Client==client))break;
            }
        }catch(Exception){/* A window closing or changing focus still needs safe withdrawal below. */}
        try{
            var left=await rpc.Request("thread/queue/list",new{threadId=id,limit=100},7);
            if(left.Values("data").Any(q=>q.Str("id")==queuedId&&q.Str("clientUserMessageId")==client)){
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
