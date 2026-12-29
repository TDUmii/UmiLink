using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace UmiLink;

// A small, closed vocabulary for the installed Codex Desktop selector. Nothing
// on the wire can specify a window, a control, coordinates or a key code.
internal static class DesktopModes
{
    internal sealed record Reading(string Effort,string Tier);
    private static readonly string[] Scale=["none","minimal","low","medium","high","xhigh","max","ultra","persistent"];
    private static readonly string[] SupportedSpeeds=["priority","default","ultrafast"];
    private static readonly Condition Docs=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document);
    private static readonly Condition Buttons=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button);
    private static readonly Condition Menus=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Menu);
    private static readonly Condition Fields=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit);
    private static readonly Condition MenuItems=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem);
    private static readonly Condition Checks=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.CheckBox);
    private static readonly Condition Status=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.StatusBar);
    private static string Clean(string label)=>Regex.Replace(label.Replace("\u200b","").Trim(),@"\s+"," ");
    private static bool Visible(AutomationElement e)=>e.Current.IsEnabled&&!e.Current.IsOffscreen;
    private static AutomationElement? One(AutomationElement root,Condition condition,Func<AutomationElement,bool>? test=null)
    {
        var items=root.FindAll(TreeScope.Descendants,condition).Cast<AutomationElement>()
            .Where(e=>Visible(e)&&(test==null||test(e))).Take(2).ToArray();
        return items.Length==1?items[0]:null;
    }
    internal static bool ModelLabel(string label,string model)
    {
        if(!Regex.IsMatch(model,@"^gpt-[0-9]+(?:\.[0-9]+)?(?:-[a-z0-9]+){0,4}$",RegexOptions.CultureInvariant)&&model!="gpt-reserve")return false;
        var prefix=model[4..].Replace('-',' ');
        var value=Regex.Replace(Clean(label),@"^GPT[- ]","",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        return value.StartsWith(prefix+" ",StringComparison.OrdinalIgnoreCase)&&value.Length<=prefix.Length+32&&
            Regex.IsMatch(value[(prefix.Length+1)..],@"^[\p{L} -]+$",RegexOptions.CultureInvariant);
    }
    internal static string[] Levels(IEnumerable<string> advertised)
    {
        var set=advertised.Distinct(StringComparer.Ordinal).ToArray();
        if(set.Length==0||set.Except(Scale).Any())return [];
        return Scale.Where(set.Contains).ToArray();
    }
    internal static int Position(string label,string model,string[] levels)
    {
        var match=Regex.Match(Clean(label),@"^(.+?), (\d{1,2}) (?:trên|of) (\d{1,2})[.]?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(!match.Success||!ModelLabel(match.Groups[1].Value,model)||
            !int.TryParse(match.Groups[2].Value,out var index)||!int.TryParse(match.Groups[3].Value,out var length)||
            length!=levels.Length||index<1||index>length)return -1;
        return index-1;
    }
    private static InvalidOperationException Mismatch()=>new("Chưa xác nhận được mức trên PC. Mở đúng chat trong Codex PC rồi thử lại.");
    private static bool? ToggleValue(AutomationElement? e)
    {
        if(e==null||!e.TryGetCurrentPattern(TogglePattern.Pattern,out var pattern))return null;
        return ((TogglePattern)pattern).Current.ToggleState switch{ToggleState.On=>true,ToggleState.Off=>false,_=>null};
    }
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool PostMessage(nint hwnd,uint msg,nuint command,nint flags);
    private static void Step(CodexWindow window,AutomationElement energy,bool increase,Func<bool> authorized)
    {
        // Only a left/right step, delivered to this HWND while its verified
        // Energy item owns keyboard focus. No global SendInput or SendKeys.
        if(!energy.Current.HasKeyboardFocus||!Visible(energy)||!authorized()||GetForegroundWindow()!=window.Hwnd)throw Mismatch();
        nuint arrow=increase?0x27u:0x25u;
        int flags=(increase?0x014d0000:0x014b0000)|1;
        if(!PostMessage(window.Hwnd,0x0100,arrow,flags))throw Mismatch();
        PostMessage(window.Hwnd,0x0101,arrow,unchecked((int)0xc0000000)|flags);
    }
    internal static string SpeedName(string value)=>Clean(value).ToLowerInvariant() switch{
        "tiêu chuẩn" or "bình thường" or "standard" or "normal" or "mặc định" or "default"=>"default",
        "nhanh" or "fast"=>"priority",
        "cực nhanh" or "siêu nhanh" or "ultrafast" or "ultra fast"=>"ultrafast",
        _=>""
    };
    internal static string MenuSpeed(string name)
    {
        var clean=Clean(name);
        foreach(string label in new[]{"Tốc độ ","Speed ","Tốc độ: ","Speed: "}){
            if(clean.StartsWith(label,StringComparison.OrdinalIgnoreCase))return SpeedName(clean[label.Length..]);
        }
        return "";
    }
    private sealed record Panel(AutomationElement Root,AutomationElement Energy,AutomationElement? Fast,AutomationElement? Persistent,
        AutomationElement? Speed,int Index,string Tier);
    private static Panel? Inspect(AutomationElement doc,string model,string[] levels,bool speed)
    {
        var popup=One(doc,Menus,e=>ModelLabel(e.Current.Name,model));
        if(popup==null)return null;
        var energy=One(popup,MenuItems,e=>Clean(e.Current.Name) is "Energy" or "Năng lượng");
        var status=One(popup,Status);
        if(status==null||energy==null)return null;
        var text=TreeWalker.RawViewWalker.GetFirstChild(status);
        if(text==null||text.Current.ControlType!=ControlType.Text)return null;
        var pos=Position(text.Current.Name,model,levels);
        if(pos<0)return null;
        var fast=One(popup,Checks,e=>Clean(e.Current.Name) is "Nhanh" or "Fast");
        var choices=One(popup,MenuItems,e=>MenuSpeed(e.Current.Name)!="");
        var ongoing=One(popup,Checks,e=>Clean(e.Current.Name) is "Persistent" or "Liên tục" or "Continuous");
        if(levels.Contains("persistent")&&ToggleValue(ongoing)!=(levels[pos]=="persistent"))return null;
        if(speed&&choices==null&&ToggleValue(fast)==null)return null;
        var tier=choices!=null?MenuSpeed(choices.Current.Name):ToggleValue(fast)==true?"priority":"default";
        return new(popup,energy,fast,ongoing,choices,pos,tier);
    }
    internal static string SpeedOption(string value)
    {
        var name=Clean(value);
        foreach(string start in new[]{"Tiêu chuẩn","Bình thường","Standard","Normal","Siêu nhanh","Cực nhanh","Ultrafast","Ultra fast","Nhanh","Fast"})
            if(name.Equals(start,StringComparison.OrdinalIgnoreCase)||name.StartsWith(start+" ",StringComparison.OrdinalIgnoreCase))
                return SpeedName(start);
        return "";
    }
    private static void SetSpeed(AutomationElement doc,Panel view,string tier,Func<bool> current)
    {
        if(!current())throw Mismatch();
        if(view.Speed==null){
            bool boost=tier=="priority";
            if(tier=="ultrafast"||view.Fast==null||ToggleValue(view.Fast)!=!boost)throw Mismatch();
            ((TogglePattern)view.Fast.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
            return;
        }
        if(MenuSpeed(view.Speed.Current.Name)!=view.Tier||!view.Speed.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var raw))throw Mismatch();
        var picker=(ExpandCollapsePattern)raw;
        if(picker.Current.ExpandCollapseState!=ExpandCollapseState.Collapsed)throw Mismatch();
        picker.Expand();
        var radios=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.RadioButton);
        for(int i=0;i<15&&current();i++){
            Thread.Sleep(60);
            var panel=One(doc,Menus,e=>MenuSpeed(e.Current.Name)==view.Tier);
            if(panel==null)continue;
            var actual=One(panel,radios,e=>SpeedOption(e.Current.Name)==view.Tier);
            var choice=One(panel,radios,e=>SpeedOption(e.Current.Name)==tier);
            if(actual==null||choice==null)continue;
            if(!actual.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var active)||!((SelectionItemPattern)active).Current.IsSelected||
                !choice.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var target)||!current()||!Visible(choice)||
                !Visible(view.Root)||SpeedOption(choice.Current.Name)!=tier)throw Mismatch();
            ((SelectionItemPattern)target).Select();
            return;
        }
        throw Mismatch();
    }
    private static void CheckConfirmation(AutomationElement doc)
    {
        var modal=One(doc,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Window));
        if(modal==null)return;
        var title=One(modal,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text),
            e=>Clean(e.Current.Name) is "Sử dụng Ultra với Quyền truy cập đầy đủ?" or "Use Ultra with Full Access?");
        if(title!=null)throw new InvalidOperationException("Codex PC cần bạn xác nhận Ultra với quyền truy cập đầy đủ. Chưa xác nhận thay đổi.");
        throw new InvalidOperationException("Codex PC đang mở hộp thoại. Hãy xử lý trên PC rồi thử lại.");
    }
    internal static bool RadioLabel(string label,string model)
    {
        if(!Regex.IsMatch(model,@"^gpt-(?:[0-9]+(?:\.[0-9]+)?(?:-[a-z0-9]+){0,4}|reserve)$",RegexOptions.CultureInvariant))return false;
        var name=Regex.Replace(Clean(label),@"^GPT[- ]","",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        return name.Equals(model[4..].Replace('-',' '),StringComparison.OrdinalIgnoreCase);
    }
    private static AutomationElement? Selector(AutomationElement doc,Func<string,bool> label)=>
        One(doc,Buttons,e=>label(e.Current.Name)&&e.Current.BoundingRectangle.Bottom>=doc.Current.BoundingRectangle.Bottom-190&&
            e.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out _));
    private static void Dismiss(AutomationElement doc)
    {
        var editor=One(doc,Fields);
        if(editor!=null)editor.SetFocus();
    }
    private static void ChooseModel(AutomationElement doc,AutomationElement pick,string previous,string requested,Func<bool> allowed)
    {
        if(previous==requested)return;
        if(!pick.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var raw)||!allowed())throw Mismatch();
        var opener=(ExpandCollapsePattern)raw;
        if(opener.Current.ExpandCollapseState!=ExpandCollapseState.Collapsed||One(doc,Menus)!=null)throw Mismatch();
        try{
            opener.Expand();
            AutomationElement? choose=null;
            for(int i=0;i<15&&allowed();i++){
                Thread.Sleep(65);
                var panel=One(doc,Menus,e=>ModelLabel(e.Current.Name,previous));
                if(panel==null)continue;
                choose=One(panel,MenuItems,e=>Clean(e.Current.Name) is "Chọn mô hình" or "Choose model" or "Select model");
                if(choose!=null)break;
            }
            if(choose==null||!choose.TryGetCurrentPattern(InvokePattern.Pattern,out var show)||!allowed())throw Mismatch();
            ((InvokePattern)show).Invoke();
            var radios=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.RadioButton);
            AutomationElement? target=null;
            for(int i=0;i<15&&allowed();i++){
                Thread.Sleep(65);
                var panel=One(doc,Menus,e=>ModelLabel(e.Current.Name,previous));
                if(panel==null)continue;
                target=One(panel,radios,e=>RadioLabel(e.Current.Name,requested));
                if(target!=null)break;
            }
            if(target==null||!target.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var item)||!allowed()||
                !RadioLabel(target.Current.Name,requested)||!Visible(target))throw new InvalidOperationException("Bảng mô hình Codex PC không có lựa chọn này.");
            if(!((SelectionItemPattern)item).Current.IsSelected)((SelectionItemPattern)item).Select();
            // Never click the choice a second time when the UI takes a moment to rerender.
            for(int i=0;i<24&&allowed();i++){
                Thread.Sleep(80);
                if(Selector(doc,name=>ModelLabel(name,requested))!=null)return;
            }
            throw Mismatch();
        }finally{
            try{
                if(allowed()&&One(doc,Menus,e=>ModelLabel(e.Current.Name,previous)||ModelLabel(e.Current.Name,requested))!=null){
                    Dismiss(doc);
                    for(int i=0;i<10&&One(doc,Menus)!=null;i++)Thread.Sleep(50);
                }
            }catch(Exception){}
        }
    }
    internal static Reading Apply(string id,string title,ModelOptions model,string? effort,string? speed,Func<bool> allowed,ModelOptions[]? switchFrom=null)
    {
        string[] levels=Levels(model.Efforts);
        if(!Guid.TryParseExact(id,"D",out _)||string.IsNullOrWhiteSpace(title)||levels.Length==0||
            effort!=null&&!levels.Contains(effort)||speed!=null&&!SupportedSpeeds.Contains(speed))throw Mismatch();
        using var window=CodexWindow.Find();
        if(window==null||!window.Valid||!allowed())throw Mismatch();
        if(window.Minimized)window.Restore();
        var root=AutomationElement.FromHandle(window.Hwnd);
        AutomationElement? Document()=>One(root,Docs,d=>Clean(d.Current.Name)==Clean(title));
        var doc=Document();
        if(doc==null){
            if(!allowed()||!window.Valid||!DesktopSteering.CanNavigate(root))throw Mismatch();
            Process.Start(new ProcessStartInfo("codex://threads/"+id){UseShellExecute=true});
            for(int i=0;i<25&&allowed()&&window.Valid;i++){
                Thread.Sleep(80);
                doc=Document();if(doc!=null)break;
            }
        }
        if(doc==null)throw Mismatch();
        if(effort!=null&&GetForegroundWindow()!=window.Hwnd){
            if(!DesktopSteering.CanNavigate(root)||!allowed())throw Mismatch();
            window.Restore();
            for(int i=0;i<10&&window.Valid&&GetForegroundWindow()!=window.Hwnd;i++)Thread.Sleep(50);
        }
        bool Current()=>allowed()&&window.Valid&&!window.Minimized&&Visible(doc)&&Clean(doc.Current.Name)==Clean(title);
        if(switchFrom!=null){
            var currentButton=Selector(doc,name=>switchFrom.Any(option=>ModelLabel(name,option.Id)))??throw Mismatch();
            var matching=switchFrom.Where(m=>ModelLabel(currentButton.Current.Name,m.Id)).ToArray();
            if(matching.Length!=1)throw Mismatch();
            ChooseModel(doc,currentButton,matching[0].Id,model.Id,Current);
        }
        var pick=Selector(doc,name=>ModelLabel(name,model.Id));
        if(pick==null||!pick.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var raw))throw Mismatch();
        var picker=(ExpandCollapsePattern)raw;
        if(!Current()||picker.Current.ExpandCollapseState!=ExpandCollapseState.Collapsed||One(doc,Menus)!=null)throw Mismatch();
        var watch=Stopwatch.StartNew();
        Panel WaitFor(Func<Panel,bool> match){
            for(int i=0;i<16&&watch.ElapsedMilliseconds<7600&&Current();i++){
                Thread.Sleep(i<2?45:65);
                try{
                    CheckConfirmation(doc);
                    var panel=Inspect(doc,model.Id,levels,model.Tiers.Contains("priority")||speed!=null);
                    if(panel!=null&&match(panel))return panel;
                }catch(ElementNotAvailableException){}
            }
            CheckConfirmation(doc);
            throw Mismatch();
        }
        try{
            picker.Expand();
            var view=WaitFor(_=>true);
            int wanted=effort==null?view.Index:Array.IndexOf(levels,effort);
            string tier=speed??view.Tier;
            if(view.Index!=wanted&&levels[view.Index]=="persistent"&&effort!="ultra"){
                if(!Current()||view.Persistent==null||ToggleValue(view.Persistent)!=true)throw Mismatch();
                ((TogglePattern)view.Persistent.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
                view=WaitFor(x=>levels[x.Index]!="persistent");
            }
            if(view.Index!=wanted&&effort=="persistent"){
                if(!Current()||view.Persistent==null||ToggleValue(view.Persistent)!=false)throw Mismatch();
                ((TogglePattern)view.Persistent.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
                view=WaitFor(x=>x.Index==wanted);
            }
            for(int i=0;view.Index!=wanted&&i<levels.Length;i++){
                int next=view.Index+Math.Sign(wanted-view.Index);
                if(!view.Energy.Current.HasKeyboardFocus&&Current())view.Energy.SetFocus();
                Step(window,view.Energy,next>view.Index,Current);
                view=WaitFor(x=>x.Index==next);
            }
            if(view.Index!=wanted)throw Mismatch();
            if(view.Tier!=tier)SetSpeed(doc,view,tier,Current);
            var final=WaitFor(x=>x.Index==wanted&&x.Tier==tier);
            return new(levels[final.Index],final.Tier);
        }finally{
            // Some Chromium builds ignore Collapse(). Returning focus only to
            // the matching, already visible composer dismisses our own menu.
            try{
                if(window.Valid&&Visible(doc)&&Clean(doc.Current.Name)==Clean(title)&&
                    One(doc,Menus,e=>ModelLabel(e.Current.Name,model.Id))!=null){
                    var editor=One(doc,Fields);
                    if(editor!=null)editor.SetFocus();else picker.Collapse();
                }
            }catch(Exception){}
        }
    }
}

internal sealed partial class CodexEngine
{
    private readonly ConcurrentDictionary<string,byte> modeLocks=new();
    private async Task DesktopModeCommand(JsonElement p,Folder folder,string actor,bool remote,Func<bool> allowed,Action<object> send)
    {
        var id=p.Str("thread",110);var rid=p.Str("rid",80);
        bool Current()=>allowed()&&Authorized(actor,remote)&&!storage.Current.Paused&&!stopQuestions.IsCancellationRequested&&
            Projects().Contains(folder)&&!active.ContainsKey(id)&&!changingThreads.ContainsKey(id);
        if(!Current()||!rpc.Desktop)throw PermissionRequired();
        if(!Guid.TryParseExact(rid,"D",out _)||!Guid.TryParseExact(id,"D",out _)||
            p.Get("changeSpeed").ValueKind is not (JsonValueKind.True or JsonValueKind.False)||
            p.Get("changeEffort").ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidOperationException("Chưa xác định được mức suy luận.");
        var model=models.SingleOrDefault(m=>m.Id==p.Str("model",100))
            ??throw new InvalidOperationException("Hãy chọn lại mô hình đang dùng trên PC.");
        var selected=model.Resolve(p);
        if(!modeLocks.TryAdd(id,0))throw new InvalidOperationException("PC đang đổi mức. Hãy đợi vài giây.");
        try{
            await CheckDesktopThread(id,folder);
            string title=threadTitles.GetValueOrDefault(id,"");
            if(title==""||title.Length>=160||threadTitles.Count(entry=>entry.Value==title)!=1)
                throw new InvalidOperationException("Cần tên chat riêng để mở đúng bảng suy luận trên PC.");
            var result=await rpc.Request("thread/list",new{limit=100,archived=false,sourceKinds=Sources,
                modelProviders=Array.Empty<string>(),useStateDbOnly=true,searchTerm=title},6);
            var same=result.Values("data").Where(t=>Title(t)==title).Select(t=>t.Str("id")).Take(2).ToArray();
            if(same.Length!=1||same[0]!=id||result.Str("nextCursor")!="")
                throw new InvalidOperationException("Không nhận diện được duy nhất một chat trên PC. Kiểm tra tên chat.");
            if(!await desktopInput.WaitAsync(1700,stopQuestions.Token))throw new InvalidOperationException("Codex PC đang nhận thao tác khác.");
            try{
                bool Permitted()=>Current()&&scopes.GetValueOrDefault(id)==folder.Id&&threadTitles.GetValueOrDefault(id)==title;
                if(!Permitted())throw PermissionRequired();
                var desired=await Task.Run(()=>DesktopModes.Apply(id,title,model,p.Is("changeEffort")?selected.Effort:null,
                    p.Is("changeSpeed")?selected.Tier:null,Permitted,p.Is("changeModel")?models:null));
                if(!Permitted())return;
                choices[id]=(model.Id,desired.Effort,desired.Tier);
                send(new{kind="desktopModeResult",thread=id,project=folder.Id,rid,model=model.Id,effort=desired.Effort,serviceTier=desired.Tier,verified=true});
                Broadcast?.Invoke(new{kind="modeChanged",thread=id,project=folder.Id,model=model.Id,effort=desired.Effort,serviceTier=desired.Tier});
            }catch(Exception ex)when(ex is ElementNotAvailableException or COMException or ArgumentException){
                throw new InvalidOperationException("Bảng suy luận trên PC vừa thay đổi. Hãy mở lại để kiểm tra.");
            }finally{desktopInput.Release();}
        }finally{modeLocks.TryRemove(id,out _);}
    }
}
