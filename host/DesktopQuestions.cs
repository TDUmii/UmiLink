using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Runtime.InteropServices;

namespace UmiLink;

// A second tap is needed only when a direct option could bring Desktop
// forward. Bind it to the authenticated phone, transport, form and option.
// Called under desktopInput. No answer text, drafts or grants go to disk.
internal sealed class ChoiceConfirmation
{
    private sealed record Offer(string Ticket,int Index,bool Remote,string Token,long Until);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string,Offer> offers=new();
    internal string Issue(string actor,bool remote,string ticket,int index,long now)
    {
        string token=Json.Id();
        offers[actor]=new(ticket,index,remote,token,now+60_000);
        return token;
    }
    internal bool Consume(string actor,bool remote,string ticket,int index,string token,long now)
        =>offers.TryRemove(actor,out var offer)&&offer.Remote==remote&&offer.Ticket==ticket&&index>=0&&offer.Index==index&&
            token==offer.Token&&now>=offer.Until-60_000&&now<=offer.Until;
    internal void Revoke(string actor)=>offers.TryRemove(actor,out _);
    internal void Clear()=>offers.Clear();
}

internal sealed class AnswerUnconfirmed():InvalidOperationException("PC chưa xác nhận kết quả của lần trả lời này.");
internal sealed class VisibleChoiceRequired():InvalidOperationException("Codex đang ở nền. Gửi lựa chọn này có thể đưa cửa sổ Codex lên trước trên PC.");

// The installed Desktop app owns its own app-server connection. Only a question
// that is actually present in the verified application can be answered via UIA.
internal static class DesktopQuestions
{
    internal record Form(string Ticket,string Document,string Prompt,string[] Options,bool Next,
        AutomationElement Input,AutomationElement[] Radios,AutomationElement Submit,AutomationElement? Skip,
        AutomationElement Group,AutomationElement Page,int[] InputIdentity,nint RootHandle);
    private static readonly string[] SendLabels=["Gửi","Submit","Send","Gửi câu trả lời","Gửi trả lời","Send answer","Submit answers","Submit answer"];
    private static readonly string[] NextLabels=["Tiếp tục","Tiếp theo","Next","Continue"];
    private static readonly string[] SkipLabels=["Bỏ qua","Skip","Skip question"];
    private static string Text(string value)=>Regex.Replace(value.Trim(),@"\s+"," ");
    private static string Name(AutomationElement e)=>Text(e.Current.Name??"");
    private static bool Is(string name,string[] options)=>options.Contains(name,StringComparer.OrdinalIgnoreCase);
    internal static bool IsQuestion(string group,string prompt,string send,bool hasSkip)
    {
        if(!hasSkip||prompt.Length is <3 or >3600||!group.Contains(prompt,StringComparison.Ordinal))return false;
        return Regex.IsMatch(group,@"^(?:Câu hỏi|Question|Questions|Câu \d+|[0-9]+ (?:of|trên) [0-9]+)(?:\s|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)
            &&(Is(send,SendLabels)||Is(send,NextLabels));
    }
    internal static string Key(int[] runtime,string doc,string text,string[] options)
        =>"desk-"+Convert.ToHexString(SHA256.HashData(Json.Bytes(new {runtime,doc,text,options})))[..32].ToLowerInvariant();
    public static Form? Current(ReplyCard? known=null)
    {
        using var window=CodexWindow.Find();
        if(window==null||!window.Valid)return null;
        var root=AutomationElement.FromHandle(window.Hwnd);
        return Find(root,known);
    }
    private static AutomationElement[] All(AutomationElement e,ControlType type)
        =>e.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,type)).Cast<AutomationElement>().ToArray();
    internal static Form? Find(AutomationElement root,ReplyCard? known=null)
    {
        var walk=TreeWalker.ControlViewWalker;
        var inputCondition=new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),
            new PropertyCondition(AutomationElement.IsPasswordProperty,false));
        Form? result=null;
        foreach(AutomationElement input in root.FindAll(TreeScope.Descendants,inputCondition))
        {
            if(!input.Current.IsEnabled||input.Current.ClassName!="ProseMirror"||input.Current.IsOffscreen)continue;
            var parent=walk.GetParent(input);
            if(parent==null||parent.Current.ControlType!=ControlType.Group)continue;
            var label=Name(parent);
            if(label.Length>(known==null?5000:10000)||label.Length<8)continue;
            var buttons=All(parent,ControlType.Button).Where(b=>!b.Current.IsOffscreen).ToArray();
            var submits=buttons.Where(b=>Is(Name(b),SendLabels)||Is(Name(b),NextLabels)).ToArray();
            var skip=buttons.LastOrDefault(b=>Is(Name(b),SkipLabels));
            if(submits.Length!=1||skip==null&&known==null||All(parent,ControlType.Edit).Length!=1)continue;
            var direct=parent.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text))
                .Cast<AutomationElement>().Select(Name).Where(s=>s.Length>2&&s is not ("Câu hỏi" or "Question" or "Questions")).ToArray();
            var prompt=known?.Questions is [var q]&&direct.Contains(q.Text)?q.Text:direct.OrderByDescending(s=>s.Length).FirstOrDefault()??"";
            var submit=submits[0];
            if(!IsQuestion(label,prompt,Name(submit),skip!=null||known!=null))continue;
            var radios=All(parent,ControlType.RadioButton);
            var options=radios.Select(Name).ToArray();
            if(options.Length>20||options.Any(s=>s.Length is 0 or >512)||options.Distinct().Count()!=options.Length)continue;
            var doc=parent;
            for(int i=0;doc!=null&&i<25&&doc.Current.ControlType!=ControlType.Document;i++)doc=walk.GetParent(doc);
            if(doc==null||doc.Current.ControlType!=ControlType.Document)continue;
            string title=Json.Limit(Name(doc),160);
            if(result!=null)return null; // Ambiguous forms must be answered on the PC.
            var ticket=Key(parent.GetRuntimeId(),title,prompt,options);
            // Editing can hide Skip. Only an already verified group may continue
            // without it. Never discover a new question from a generic editor.
            if(skip==null&&known?.Ticket!=ticket)continue;
            result=new(ticket,title,prompt,options,Is(Name(submit),NextLabels),input,radios,submit,skip,parent,doc,input.GetRuntimeId(),root.Current.NativeWindowHandle);
        }
        return result;
    }
    public static ReplyCard ToCard(Form f,string thread,string project)
        =>new(f.Ticket,thread,project,"question","","",
           [new QuestionField("reply","",f.Prompt,false,f.Options,[])],true,"desktop",Json.Now,f.Document,f.Next);
    private static void RequireVisible(Form form,Func<bool>? buttonOnly=null)
    {
        if(CodexWindow.CanInteract(form.RootHandle))return;
        if(buttonOnly!=null&&CodexWindow.CanPress(form.RootHandle)&&!form.Page.Current.IsOffscreen&&
            !form.Group.Current.IsOffscreen&&form.Page.Current.IsEnabled&&form.Group.Current.IsEnabled){
            if(InputValue(form.Input)!="")throw new InvalidOperationException("PC có bản nháp khác. Umi Link giữ nguyên bản nháp đó.");
            if(!buttonOnly())throw new VisibleChoiceRequired();
            return;
        }
        throw new InvalidOperationException(buttonOnly==null
            ?"Đưa đúng câu hỏi Codex lên trước trên PC rồi nhấn gửi lại. Câu trả lời vẫn được giữ trên điện thoại."
            :"PC chưa sẵn sàng nhận lựa chọn. Giữ đúng câu hỏi trong cửa sổ Codex, không thu nhỏ, rồi nhấn gửi lại.");
    }
    private static void Invoke(Form form,AutomationElement button,Func<bool> allowed,Func<bool>? buttonOnly=null)
    {
        if(!button.Current.IsEnabled||button.Current.IsOffscreen||
            !button.TryGetCurrentPattern(InvokePattern.Pattern,out var op))throw new InvalidOperationException("Nút xác nhận trên PC chưa sẵn sàng.");
        RequireVisible(form,buttonOnly);
        if(!allowed())throw new InvalidOperationException("Quyền trả lời câu hỏi trên PC đã tắt.");
        ((InvokePattern)op).Invoke();
    }
    private static string InputValue(AutomationElement field)=>NormalizeAnswer(RawValue(field));
    private static string RawValue(AutomationElement field)
    {
        if(!field.TryGetCurrentPattern(ValuePattern.Pattern,out var raw)||field.Current.IsPassword||((ValuePattern)raw).Current.IsReadOnly)
            throw new InvalidOperationException("Không thể kiểm tra ô nhập của câu hỏi trên PC.");
        return ((ValuePattern)raw).Current.Value;
    }
    internal static bool HasSelection(AutomationElement radio)
        =>radio.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var pattern)&&((SelectionItemPattern)pattern).Current.IsSelected;
    internal static string NormalizeAnswer(string text)=>text.Replace("\u200b","").Replace("\r\n","\n").Replace('\r','\n').Trim();
    internal static bool CanUseDraft(string draft,string answer,bool typed)
        =>draft==""||typed&&answer!=""&&NormalizeAnswer(draft)==NormalizeAnswer(answer);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint hwnd,uint flags);
    [DllImport("user32.dll")] private static extern bool PostMessage(nint hwnd,uint msg,nuint value,nint flags);
    private static void CommitFreeText(Form form,string answer,Func<bool> allowed)
    {
        // Chromium can expose ValuePattern's new text to accessibility without
        // firing a DOM input event. Send one fixed space to this editor's own
        // verified Chromium widget. No global keys, clipboard, or Enter.
        var node=form.Page;
        nint widget=0;
        for(int i=0;node!=null&&i<16;i++){
            if(node.Current.NativeWindowHandle!=0&&node.Current.ClassName.StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal)){
                widget=node.Current.NativeWindowHandle;
                break;
            }
            node=TreeWalker.RawViewWalker.GetParent(node);
        }
        if(widget==0||form.RootHandle==0||GetAncestor(widget,2)!=form.RootHandle||!form.Page.Current.IsEnabled||form.Page.Current.IsOffscreen||Json.Limit(Name(form.Page),160)!=form.Document)
            throw new InvalidOperationException("Chưa xác định được cửa sổ nhập câu trả lời.");
        if(!allowed()||InputValue(form.Input)!=answer)
            throw new InvalidOperationException("Nội dung câu trả lời hoặc quyền vừa thay đổi.");
        RequireVisible(form);
        if(form.Input.TryGetCurrentPattern(TextPattern.Pattern,out var pattern)){
            var end=((TextPattern)pattern).DocumentRange;
            end.MoveEndpointByRange(TextPatternRangeEndpoint.Start,end,TextPatternRangeEndpoint.End);
            RequireVisible(form);end.Select();
        }
        if(!form.Input.Current.HasKeyboardFocus||form.Input.Current.IsOffscreen)
            throw new InvalidOperationException("Ô trả lời đã mất tiêu điểm. Chưa gửi.");
        var original=RawValue(form.Input);
        var disabled=!form.Submit.Current.IsEnabled;
        if(NormalizeAnswer(original)!=answer||!allowed()||!form.Input.Current.HasKeyboardFocus||
            !CodexWindow.CanInteract(form.RootHandle)||!PostMessage(widget,0x0102,0x20,1))
            throw new InvalidOperationException("Không thể cập nhật ô trả lời trong Codex PC.");
        for(int i=0;i<15;i++){
            Thread.Sleep(70);
            var actual=RawValue(form.Input);
            if(NormalizeAnswer(actual)!=answer)break;
            if(actual!=original||disabled&&form.Submit.Current.IsEnabled)return;
        }
        throw new InvalidOperationException("PC đã hiện chữ nhưng chưa nhận thao tác nhập. Mở đúng câu hỏi trên PC rồi thử lại.");
    }
    internal static bool Advanced(bool samePage,bool originalPresent,bool nextRequired,bool differentQuestion,bool composerReady)
        =>samePage&&!originalPresent&&(differentQuestion||!nextRequired&&composerReady);
    private static bool Advanced(Form original,Form? after)
    {
        // Losing UIA, minimizing the window, switching tabs, or a transient
        // rerender must never be interpreted as an acknowledgement.
        var doc=original.Page;
        if(doc.Current.IsOffscreen||!doc.Current.IsEnabled||Json.Limit(Name(doc),160)!=original.Document)return false;
        if(after!=null){
            if(after.Ticket==original.Ticket||after.Document!=original.Document||after.Prompt==original.Prompt)return false;
            return Automation.Compare(after.Page,doc);
        }
        if(original.Next)return false;
        bool visible=false;
        try{visible=!original.Group.Current.IsOffscreen&&Name(original.Group).Contains(original.Prompt,StringComparison.Ordinal);}
        catch(ElementNotAvailableException){}
        if(visible)return false;
        var groups=All(doc,ControlType.Group);
        if(groups.Any(g=>!g.Current.IsOffscreen&&IsQuestion(Name(g),original.Prompt,"Submit",true)&&
            All(g,ControlType.Edit).Any(e=>!e.Current.IsOffscreen&&e.Current.ClassName=="ProseMirror")))return false;
        var editor=All(doc,ControlType.Edit).Any(e=>e.Current.ClassName=="ProseMirror"&&!e.Current.IsOffscreen&&
            !e.Current.IsPassword&&e.Current.IsEnabled&&!e.GetRuntimeId().SequenceEqual(original.InputIdentity));
        var running=All(doc,ControlType.Button).Any(b=>!b.Current.IsOffscreen&&b.Current.IsEnabled&&
            Name(b) is "Ngừng" or "Dừng" or "Stop" or "Stop generating");
        return Advanced(true,false,false,false,editor||running);
    }
    internal static bool DirectChoice(ReplyCard card,JsonElement payload)
        =>card is {Source:"desktop",Type:"question",CanAccept:true,Questions:[var choice]}&&
            !choice.Secret&&choice.Id=="reply"&&payload.Is("accept")&&!payload.Get("custom").Is("reply")&&
            choice.Options.Count(o=>o==payload.Get("answers").Str("reply",4097))==1;
    internal static void Respond(ReplyCard expected,JsonElement payload,Func<bool> allowed,Func<Form?> read,Action<string>? progress=null,
        Func<bool>? confirmedChoice=null,Func<bool>? canObserve=null)
    {
        _=QuestionForms.Result(payload,expected,false);
        // A phone tap can invoke just the exact visible radio and its own
        // submit button. Editing arbitrary text and Skip still require focus.
        Func<bool>? buttonOnly=DirectChoice(expected,payload)?confirmedChoice:null;
        Form Same()
        {
            if(!allowed())throw new InvalidOperationException("Quyền trả lời câu hỏi trên PC đã tắt.");
            var f=read();
            if(f==null||f.Next!=expected.Next||f.Ticket!=expected.Ticket||f.Prompt!=expected.Questions[0].Text||!f.Options.SequenceEqual(expected.Questions[0].Options))
                throw new InvalidOperationException("Câu hỏi trên PC đã thay đổi. Chưa xác nhận được câu trả lời.");
            RequireVisible(f,buttonOnly);return f;
        }
        bool accept=payload.Is("accept");
        var form=Same();
        var answer=accept?NormalizeAnswer(QuestionForms.Answer(payload,expected.Questions[0])):"";
        int selected=payload.Get("custom").Is("reply")?-1:Array.IndexOf(form.Options,answer);
        bool typed=accept&&selected<0;
        if(typed&&(answer.Length==0||answer.Any(c=>char.IsControl(c)&&c!='\n'&&c!='\t')))
            throw new InvalidOperationException("Câu trả lời trống hoặc có ký tự không được hỗ trợ.");
        void Submit(AutomationElement button,Func<bool>? direct=null){
            try{Invoke(form,button,allowed,direct);}
            catch(Exception e)when(e is ElementNotAvailableException or COMException){throw new AnswerUnconfirmed();}
        }
        var draft=InputValue(form.Input);
        if(!CanUseDraft(draft,answer,typed))throw new InvalidOperationException("PC có bản nháp khác. Umi Link giữ nguyên bản nháp đó.");
        if(!accept)
        {
            if(form.Skip==null)throw new InvalidOperationException("Không tìm thấy nút bỏ qua.");
            Submit(form.Skip);
        }
        else
        {
            bool Matches(Form f){
                var value=InputValue(f.Input);
                return typed?value==answer:value==""&&HasSelection(f.Radios[selected]);
            }
            if(typed){
                // ProseMirror must enter its free-answer mode before setting
                // the value. Never use the global clipboard or simulated Enter.
                Form Focus(Form source){
                    if(!source.Input.Current.HasKeyboardFocus){RequireVisible(source);source.Input.SetFocus();}
                    for(int i=0;i<9;i++){
                        Thread.Sleep(55);source=Same();
                        if(source.Input.Current.HasKeyboardFocus)return source;
                    }
                    throw new InvalidOperationException("Chưa chọn được ô trả lời trên PC. Hãy mở đúng câu hỏi rồi thử lại.");
                }
                form=Focus(form);
                draft=InputValue(form.Input);
                if(!CanUseDraft(draft,answer,true))throw new InvalidOperationException("Bản nháp trên PC vừa thay đổi. Chưa gửi.");
                if(draft==""){
                    if(!allowed())throw new InvalidOperationException("Quyền trả lời câu hỏi trên PC đã tắt.");
                    var editor=(ValuePattern)form.Input.GetCurrentPattern(ValuePattern.Pattern);
                    RequireVisible(form);editor.SetValue(answer);
                    Thread.Sleep(75);form=Same();
                }
                if(draft==""||!form.Submit.Current.IsEnabled){
                    // Wait out the accessibility edit before the DOM input.
                    Thread.Sleep(100);form=Focus(Same());
                    CommitFreeText(form,answer,allowed);
                    Thread.Sleep(195);
                }
            }else if(!HasSelection(form.Radios[selected]))Invoke(form,form.Radios[selected],allowed,buttonOnly);
            // Do not trust the first accessibility echo. Wait for the editor
            // and its enabled submit action to settle across consecutive reads.
            int stable=0;
            for(int i=0;i<24&&stable<3;i++){
                Thread.Sleep(62);form=Same();
                stable=Matches(form)&&form.Submit.Current.IsEnabled?stable+1:0;
            }
            if(stable<3)throw new InvalidOperationException("PC chưa nhận đủ nội dung hoặc nút Gửi chưa sẵn sàng. Chưa gửi.");
            if(typed){
                progress?.Invoke("filled");
                // Invoke once. A separate focus click can submit the same
                // button twice in Chromium when the form stays on screen.
                Thread.Sleep(75);
            }
            form=Same();
            if(!Matches(form)||!form.Submit.Current.IsEnabled||!allowed())
                throw new InvalidOperationException("Câu trả lời trên PC vừa thay đổi. Chưa gửi.");
            Submit(form.Submit,buttonOnly);
        }
        progress?.Invoke("checking");
        int confirmed=0;
        var watch=System.Diagnostics.Stopwatch.StartNew();
        // The only operation left is observing this exact page. A brief
        // network loss after Invoke must not cause a second click or a false error.
        while(watch.ElapsedMilliseconds<8500){
            Thread.Sleep(watch.ElapsedMilliseconds<2000?105:235);
            if(!(canObserve??allowed)())throw new AnswerUnconfirmed();
            try{
                var after=read();
                confirmed=Advanced(form,after)?confirmed+1:0;
                if(confirmed>=3)return;
            }catch(Exception e)when(e is ElementNotAvailableException or System.Runtime.InteropServices.COMException){confirmed=0;}
        }
        throw new AnswerUnconfirmed();
    }
}
