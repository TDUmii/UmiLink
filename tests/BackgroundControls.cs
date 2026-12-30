using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using UmiLink;
using Xunit.Abstractions;

namespace UmiLink.Tests;

// An isolated non-activating WebView. All UIA searches are rooted at this
// test's own HWND. No Codex window, user session or global input is used.
public sealed class BackgroundControls(ITestOutputHelper log)
{
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] private static extern nint Style(nint window,int field);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] private static extern nint Style(nint window,int field,nint value);
    private sealed class DesktopFactAttribute:FactAttribute
    {
        public DesktopFactAttribute()
        {
            if(Environment.GetEnvironmentVariable("UMI_TEST_BUTTONS")!="local")
                Skip="Set UMI_TEST_BUTTONS=local on an unlocked Windows desktop with WebView2.";
        }
    }

    [DesktopFact]
    public async Task BackgroundRequestsNeedConsentAndSteerNeverActivatesAWindow()
    {
        // Invoking a confirmed action can legitimately activate Chromium.
        // Test each positive action last in its own background window.
        await TestWindow(false);
        await TestWindow(true);
    }

    private async Task TestWindow(bool choiceOnly)
    {
        var result=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var closed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var profile=new Scratch();
        var thread=new Thread(()=>{
            var dispatcher=Dispatcher.CurrentDispatcher;
            var web=new WebView2();
            var window=new Window{Content=web,Width=610,Height=490,ShowInTaskbar=false,ShowActivated=false,
                WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Opacity=0,Title="Umi Link isolated controls"};
            int activated=0;
            window.Activated+=(_,_)=>activated++;
            window.SourceInitialized+=(_,_)=>{
                // Keep the synthetic host out of the foreground even if
                // Windows cycles to the next window while a page is loading.
                var testHost=new WindowInteropHelper(window).Handle;
                Style(testHost,-20,Style(testHost,-20)|0x08000000); // WS_EX_NOACTIVATE
            };
            window.Loaded+=async (_,_)=>{
                try{
                    var env=await CoreWebView2Environment.CreateAsync(null,profile.Path,new CoreWebView2EnvironmentOptions(
                        "--force-renderer-accessibility --disable-background-timer-throttling --disable-background-networking"));
                    env.BrowserProcessExited+=(_,_)=>closed.TrySetResult();
                    await web.EnsureCoreWebView2Async(env);
                    var hwnd=new WindowInteropHelper(window).Handle;
                    int native=0;
                    HwndSource.FromHwnd(hwnd)!.AddHook((nint handle,int message,nint parameter,nint data,ref bool handled)=>{
                        if(message==6&&((long)parameter&0xffff)!=0)native++; // WM_ACTIVATE, not WA_INACTIVE
                        return 0;
                    });
                    using var target=new CodexWindow(Process.GetCurrentProcess(),hwnd);
                    async Task Load(string page){
                        var loaded=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                        void Ready(object? sender,CoreWebView2NavigationCompletedEventArgs e)=>loaded.TrySetResult(e.IsSuccess);
                        web.NavigationCompleted+=Ready;
                        web.NavigateToString(page);
                        Assert.True(await loaded.Task.WaitAsync(TimeSpan.FromSeconds(15)));
                        web.NavigationCompleted-=Ready;
                        await Task.Delay(380);
                        Assert.False(target.Foreground);
                        Assert.True(CodexWindow.CanPress(hwnd));
                    }
                    if(choiceOnly){
                        await Load(Question.Replace("DRAFT",""));
                        await Task.Run(()=>{
                            var root=AutomationElement.FromHandle(hwnd);
                            var form=DesktopQuestions.Find(root);
                            Assert.NotNull(form);
                            var choice=DesktopQuestions.ToCard(form,"demo","fixture");
                            var payload=JsonSerializer.SerializeToElement(new{accept=true,answers=new{reply="Màu tím"}});
                            DesktopQuestions.Respond(choice,payload,()=>true,()=>DesktopQuestions.Find(root,choice),null,()=>true);
                        });
                        using var sent=JsonDocument.Parse(await web.ExecuteScriptAsync("window.snapshot()"));
                        Assert.Equal("Màu tím",sent.RootElement.Str("picked"));
                        Assert.Equal(1,sent.RootElement.Num("submits"));
                        Assert.Equal(0,sent.RootElement.Num("typed"));
                        log.WriteLine("Confirmed option submitted exactly once, no text entry.");
                        result.TrySetResult();return;
                    }
                    foreach(var mode in new[]{"other","custom","skip","revoked","draft","changed","choice"}){
                        await Load(Question.Replace("DRAFT",mode=="draft"?"Đang viết trên PC":""));
                        var outcome=await Task.Run(()=>{
                            var root=AutomationElement.FromHandle(hwnd);
                            var form=DesktopQuestions.Find(root);
                            for(int i=0;i<10&&form==null;i++){Thread.Sleep(120);form=DesktopQuestions.Find(root);}
                            Assert.NotNull(form);
                            var card=DesktopQuestions.ToCard(form,"demo","fixture");
                            if(mode=="changed")card=card with{Ticket="different"};
                            var payload=JsonSerializer.SerializeToElement(new{accept=mode!="skip",
                                answers=new{reply=mode=="other"?"Một lựa chọn khác":"Màu tím"},custom=new{reply=mode=="custom"}});
                            try{
                                DesktopQuestions.Respond(card,payload,()=>true,()=>DesktopQuestions.Find(root,card),null,mode=="revoked"?null:()=>false);
                                return "ok";
                            }catch(VisibleChoiceRequired){return "confirm";}
                            catch(InvalidOperationException e){return e.Message;}
                        });
                        var answer=await web.ExecuteScriptAsync("window.snapshot()");
                        log.WriteLine("{0} · {1} · {2} · Windows active={3}/{4}, front={5}",mode,outcome,answer,activated,native,target.Foreground);
                        Assert.NotEqual("ok",outcome);
                        Assert.Equal(mode=="choice",outcome=="confirm");
                        using var doc=JsonDocument.Parse(answer);
                        var value=doc.RootElement;
                        Assert.Equal(0,value.Num("submits"));
                        Assert.Equal("",value.Str("picked"));
                        Assert.Equal(0,value.Num("typed"));
                        // Chromium can focus an element in its own document
                        // without activating its top-level Windows window.
                        Assert.Equal(0,activated);Assert.Equal(0,native);
                        Assert.False(target.Foreground);
                    }
                    foreach(var mode in new[]{"wrong","duplicate","draft","embedded","revoked","second","first"}){
                        await Load(Queue.Replace("SECOND_TITLE",mode=="duplicate"?"Tin thứ nhất":"Tin thứ hai")
                            .Replace("DRAFT",mode=="draft"?"Tôi đang gõ":mode=="embedded"?"<span contenteditable='false' role='img' aria-label='Tệp đính kèm'>📁</span>":""));
                        int reservations=0;
                        var invoked=await Task.Run(()=>{
                            string title=mode=="wrong"?"Chat khác":"Kiểm tra hàng đợi";
                            string text=mode=="second"?"Tin thứ hai":"Tin thứ nhất";
                            var root=AutomationElement.FromHandle(hwnd);
                            var doc=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
                            var field=doc.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
                            var child=TreeWalker.RawViewWalker.GetFirstChild(field);
                            var range=((TextPattern)field.GetCurrentPattern(TextPattern.Pattern)).DocumentRange;
                            log.WriteLine("Fixture {0}: chars={1} valueLength={2} child={3} rangeElements={4} blank={5}",mode,
                                string.Join(",",range.GetText(40).Select(c=>(int)c)),field.TryGetCurrentPattern(ValuePattern.Pattern,out var val)?((ValuePattern)val).Current.Value.Length:-1,
                                child?.Current.ControlType.ProgrammaticName??"none",range.GetChildren().Length,DesktopSteering.BlankEditor(doc));
                            if(mode is "draft" or "embedded")Assert.False(DesktopSteering.BlankEditor(doc));
                            var matched=DesktopSteering.Find(root,title,text);
                            if(mode is "wrong" or "duplicate")Assert.Null(matched);
                            else{Assert.NotNull(matched);Assert.Equal(mode=="second"?"two":"one",matched.Current.AutomationId);}
                            return DesktopSteering.ApplyTo(target,title,text,()=>mode!="revoked",()=>Interlocked.Increment(ref reservations)==1,false,()=>true);
                        });
                        await Task.Delay(160);
                        var pressed=await web.ExecuteScriptAsync("window.snapshot()");
                        log.WriteLine("{0} · {1} · Windows active={2}/{3}, front={4}",mode,pressed,activated,native,target.Foreground);
                        using var doc=JsonDocument.Parse(pressed);
                        var state=doc.RootElement;
                        Assert.False(invoked);
                        Assert.Equal(0,reservations);
                        Assert.Equal(0,state.Num("first"));Assert.Equal(0,state.Num("second"));
                        Assert.Equal(0,activated);Assert.Equal(0,native);
                        Assert.False(target.Foreground);
                    }
                    // The question's free-answer field and the ordinary
                    // composer can both be present before the user answers.
                    const string extra="<div contenteditable='true' role='textbox' class='ProseMirror'></div>";
                    foreach(bool draft in new[]{true,false}){
                        await Load(Question.Replace("DRAFT",draft?"Đáp án đang nhập":"").Replace("</body>",extra+"</body>"));
                        await Task.Run(()=>{
                            var root=AutomationElement.FromHandle(hwnd);
                            var doc=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
                            Assert.Equal(!draft,DesktopSteering.BlankEditor(doc));
                        });
                    }
                    await Load(Queue.Replace("SECOND_TITLE","Tin thứ hai").Replace("DRAFT",""));
                    int claims=0;
                    // Use synthetic last-input state, never wait for the
                    // actual operator to stop typing on their own machine.
                    Task<bool> Attempt(bool idle)=>Task.Run(()=>DesktopSteering.ApplyTo(target,
                        "Kiểm tra hàng đợi","Tin thứ nhất",()=>true,()=>Interlocked.Increment(ref claims)==1,true,()=>idle));
                    Assert.False(await Attempt(false));
                    Assert.Equal(0,claims);
                    Assert.True(await Attempt(true));
                    await Task.Delay(180);
                    using var pressedOnce=JsonDocument.Parse(await web.ExecuteScriptAsync("window.snapshot()"));
                    Assert.Equal(1,claims);Assert.Equal(1,pressedOnce.RootElement.Num("first"));Assert.Equal(0,pressedOnce.RootElement.Num("second"));
                    log.WriteLine("Confirmed targeted steer invoked only the first matching row.");
                    result.TrySetResult();
                }catch(Exception e){result.TrySetException(e);}
                finally{
                    window.Content=null;web.Dispose();window.Close();
                    await Task.WhenAny(closed.Task,Task.Delay(4000));
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.ApplicationIdle);
                }
            };
            window.Show();Dispatcher.Run();stopped.TrySetResult();
        });
        thread.SetApartmentState(ApartmentState.STA);thread.IsBackground=true;thread.Start();
        try{await result.Task.WaitAsync(TimeSpan.FromSeconds(105));}
        finally{
            await stopped.Task.WaitAsync(TimeSpan.FromSeconds(25));
            // Bound the lifetime of accessibility COM wrappers in this test
            // before disposing the isolated WebView2 profile on a busy PC.
            GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
            for(int n=0;n<80;n++){
                try{profile.Dispose();break;}
                catch(IOException)when(n<79){await Task.Delay(400);}
                catch(UnauthorizedAccessException)when(n<79){await Task.Delay(400);}
                catch(Exception e)when(!result.Task.IsCompletedSuccessfully){log.WriteLine("Test profile cleanup: "+e.GetType().Name);break;}
            }
        }
    }
    private const string Question="""
    <!doctype html><html lang="vi"><head><meta charset="utf-8"><title>Câu hỏi mẫu</title>
    <style>label,button,[role=textbox]{display:block;padding:12px;margin:8px;min-height:24px}</style></head><body>
    <div role="group" id="box" aria-label="Câu hỏi Bạn chọn màu nào? Bỏ qua Gửi"><span>Bạn chọn màu nào?</span>
    <label><input type="radio" name="choice" value="Xanh" checked>Xanh</label>
    <label><input type="radio" name="choice" value="Màu tím">Màu tím</label>
    <div role="textbox" contenteditable="true" class="ProseMirror" id="field">DRAFT</div>
    <button id="skip">Bỏ qua</button><button id="submit">Gửi</button></div>
    <script>
    let submits=0,typed=0,activations=0,picked=''
    window.snapshot=()=>({submits,picked,typed,activations})
    window.addEventListener('focus',()=>activations++)
    document.querySelector('#field').oninput=()=>typed++
    document.querySelectorAll('button').forEach(b=>b.onclick=()=>{
      submits++;picked=document.querySelector('input:checked').value
      document.body.innerHTML='<main><button>Ngừng</button><div role="textbox" contenteditable="true" class="ProseMirror"></div></main>'
    })
    </script></body></html>
    """;
    private const string Queue="""
    <!doctype html><html lang="vi"><head><meta charset="utf-8"><title>Kiểm tra hàng đợi</title>
    <style>button,[role=textbox]{min-height:29px;margin:6px}</style></head><body><button>Ngừng</button>
    <div role="group" aria-label="Dòng một"><button aria-label="Xem trước tin nhắn thứ 1 trong hàng đợi: Tin thứ nhất">Xem</button>
    <button id="one">Chuyển hướng</button></div>
    <div role="group" aria-label="Dòng hai"><button aria-label="Xem trước tin nhắn thứ 2 trong hàng đợi: SECOND_TITLE">Xem</button>
    <button id="two">Chuyển hướng</button></div>
    <div contenteditable="true" role="textbox" class="ProseMirror">DRAFT</div>
    <script>let first=0,second=0,activations=0;window.snapshot=()=>({first,second,activations})
    window.addEventListener('focus',()=>activations++)
    document.querySelector('#one').onclick=()=>first++;document.querySelector('#two').onclick=()=>second++
    </script></body></html>
    """;
}
