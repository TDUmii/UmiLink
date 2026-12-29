using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace UmiLink;

// The installed Desktop app owns its own app-server connection. Only a question
// that is actually present in the verified application can be answered via UIA.
internal static class DesktopQuestions
{
    internal record Form(string Ticket,string Document,string Prompt,string[] Options,bool Next,
        AutomationElement Input,AutomationElement[] Radios,AutomationElement Submit,AutomationElement? Skip);
    private static readonly string[] SendLabels=["Gửi","Submit","Send","Gửi câu trả lời","Submit answers","Submit answer"];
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
    public static Form? Current()
    {
        using var window=CodexWindow.Find();
        if(window==null||!window.Valid)return null;
        var root=AutomationElement.FromHandle(window.Hwnd);
        return Find(root);
    }
    private static AutomationElement[] All(AutomationElement e,ControlType type)
        =>e.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,type)).Cast<AutomationElement>().ToArray();
    internal static Form? Find(AutomationElement root)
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
            if(label.Length>5000||label.Length<8)continue;
            var buttons=All(parent,ControlType.Button).Where(b=>!b.Current.IsOffscreen).ToArray();
            var submits=buttons.Where(b=>Is(Name(b),SendLabels)||Is(Name(b),NextLabels)).ToArray();
            var skip=buttons.LastOrDefault(b=>Is(Name(b),SkipLabels));
            if(submits.Length!=1||skip==null||All(parent,ControlType.Edit).Length!=1)continue;
            var direct=parent.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text))
                .Cast<AutomationElement>().Select(Name).Where(s=>s.Length>2&&s is not ("Câu hỏi" or "Question" or "Questions")).ToArray();
            var prompt=direct.OrderByDescending(s=>s.Length).FirstOrDefault()??"";
            var submit=submits[0];
            if(!IsQuestion(label,prompt,Name(submit),skip!=null))continue;
            var radios=All(parent,ControlType.RadioButton);
            var options=radios.Select(Name).ToArray();
            if(options.Length>20||options.Any(s=>s.Length is 0 or >512)||options.Distinct().Count()!=options.Length)continue;
            var doc=parent;
            for(int i=0;doc!=null&&i<25&&doc.Current.ControlType!=ControlType.Document;i++)doc=walk.GetParent(doc);
            if(doc==null||doc.Current.ControlType!=ControlType.Document)continue;
            string title=Json.Limit(Name(doc),160);
            if(result!=null)return null; // Ambiguous forms must be answered on the PC.
            result=new(Key(parent.GetRuntimeId(),title,prompt,options),title,prompt,options,Is(Name(submit),NextLabels),input,radios,submit,skip);
        }
        return result;
    }
    public static ReplyCard ToCard(Form f,string thread,string project)
        =>new(f.Ticket,thread,project,"question","","",
           [new QuestionField("reply","",f.Prompt,false,f.Options,[])],true,"desktop",Json.Now,f.Document,f.Next);
    private static void Invoke(AutomationElement button)
    {
        if(!button.Current.IsEnabled||button.Current.IsOffscreen||
            !button.TryGetCurrentPattern(InvokePattern.Pattern,out var op))throw new InvalidOperationException("Nút xác nhận trên PC chưa sẵn sàng.");
        ((InvokePattern)op).Invoke();
    }
    private static string InputValue(AutomationElement field)
    {
        if(!field.TryGetCurrentPattern(ValuePattern.Pattern,out var raw)||field.Current.IsPassword||((ValuePattern)raw).Current.IsReadOnly)
            throw new InvalidOperationException("Không thể kiểm tra ô nhập của câu hỏi trên PC.");
        return ((ValuePattern)raw).Current.Value.Replace("\u200b","").Replace("\r\n","\n").Trim();
    }
    internal static bool HasSelection(AutomationElement radio)
        =>radio.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var pattern)&&((SelectionItemPattern)pattern).Current.IsSelected;
    internal static void Respond(ReplyCard expected,JsonElement payload,Func<bool> allowed,Func<Form?> read)
    {
        Form Same()
        {
            if(!allowed())throw new InvalidOperationException("Quyền trả lời câu hỏi trên PC đã tắt.");
            var f=read();
            if(f==null||f.Next!=expected.Next||f.Ticket!=expected.Ticket||f.Prompt!=expected.Questions[0].Text||!f.Options.SequenceEqual(expected.Questions[0].Options))
                throw new InvalidOperationException("Câu hỏi trên PC đã thay đổi hoặc đã được trả lời.");
            return f;
        }
        _=QuestionForms.Result(payload,expected,false);
        var form=Same();
        if(InputValue(form.Input)!="")throw new InvalidOperationException("Bạn đang nhập câu trả lời trên PC. Umi Link giữ nguyên bản nháp đó.");
        if(!payload.Is("accept"))
        {
            if(form.Skip==null)throw new InvalidOperationException("Không tìm thấy nút bỏ qua.");
            Invoke(form.Skip);
        }
        else
        {
            var answer=QuestionForms.Answer(payload,expected.Questions[0]).Replace("\r\n","\n");
            int selected=Array.IndexOf(form.Options,answer);
            if(selected>=0)
            {
                if(!HasSelection(form.Radios[selected]))Invoke(form.Radios[selected]);
            }
            else
            {
                if(answer.Any(c=>char.IsControl(c)&&c!='\n'&&c!='\t'))throw new InvalidOperationException("Câu trả lời có ký tự không được hỗ trợ.");
                ((ValuePattern)form.Input.GetCurrentPattern(ValuePattern.Pattern)).SetValue(answer);
            }
            bool matched=false;
            for(int i=0;i<12;i++)
            {
                Thread.Sleep(55);
                form=Same();
                var value=InputValue(form.Input);
                matched=selected>=0?HasSelection(form.Radios[selected])&&value=="":value==answer;
                if(matched&&form.Submit.Current.IsEnabled)break;
            }
            if(!matched||!form.Submit.Current.IsEnabled||!allowed())throw new InvalidOperationException("Chưa xác minh được lựa chọn trên PC. Chưa gửi.");
            form=Same();
            var confirmed=InputValue(form.Input);
            if(selected>=0?confirmed!=""||!HasSelection(form.Radios[selected]):confirmed!=answer)
                throw new InvalidOperationException("Lựa chọn trên PC vừa thay đổi. Chưa gửi.");
            Invoke(form.Submit);
        }
        int misses=0;
        for(int i=0;i<18;i++)
        {
            Thread.Sleep(65);
            var after=read();
            if(after?.Ticket==expected.Ticket){misses=0;continue;}
            if(after!=null||++misses>=2)return;
        }
        throw new InvalidOperationException("PC chưa xác nhận. Hãy kiểm tra câu hỏi trước khi gửi lại.");
    }
}
