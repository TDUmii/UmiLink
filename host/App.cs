using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Forms = System.Windows.Forms;

namespace UmiLink;

internal sealed class App : Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        if(args.Length>0&&args[0]=="--apply-update")return UpdateInstaller.Run(args);
        using var singleton=new Mutex(true,@"Local\UmiLink.Main.v1",out bool first);
        using var wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\UmiLink.Wake.v1");
        bool silent=args.Contains("--background",StringComparer.Ordinal);
        if(!first) {if(!silent)wake.Set();return 0;}
        var app=new App{ShutdownMode=ShutdownMode.OnMainWindowClose};
        try
        {
            // An MSIX parent and an Explorer launch can see different LocalAppData
            // directories. Keep the identity and workspace at one stable user path.
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".umilink");
            var main=new HostWindow(new Storage(dir));
            app.MainWindow=main;
            _=Task.Run(UpdateInstaller.RefreshRegistration);
            _=Task.Run(UpdateInstaller.Prune);
            var registration=ThreadPool.RegisterWaitForSingleObject(wake,(_,_)=>main.Dispatcher.BeginInvoke(main.ShowApp),null,-1,false);
            main.Start(silent,args.Contains("--show",StringComparer.Ordinal));
            if(args.Contains("--update-failed",StringComparer.Ordinal))main.UpdateFailed();
            var code=app.Run();
            registration.Unregister(null);return code;
        }
        catch(Exception e)
        {
            if(!silent)MessageBox.Show(Json.ShortError(e),"Umi Link",MessageBoxButton.OK,MessageBoxImage.Error);
            return 1;
        }
    }
}

internal sealed class HostWindow : Window
{
    private const string Origin="https://umi.invalid/";
    private readonly WebView2 view = new();
    private readonly Forms.NotifyIcon tray;
    private readonly Shell bridge;
    private readonly Storage store;
    private bool exit,ready,closed;
    private bool booting;
    private int framesWaiting;
    public HostWindow(Storage storage)
    {
        store=storage;
        Title="Umi Link · Codex";WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Width=Math.Min(1190,SystemParameters.WorkArea.Width*.94);Height=Math.Min(818,SystemParameters.WorkArea.Height*.94);
        MinWidth=850;MinHeight=590;
        Background=new SolidColorBrush(Color.FromRgb(19,21,30));
        Icon=BitmapFrame.Create(new Uri("pack://application:,,,/UmiLink;component/umi.ico"));
        WindowStyle=WindowStyle.None;
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,CornerRadius=new CornerRadius(8),
            ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false});
        view.DefaultBackgroundColor=System.Drawing.Color.FromArgb(19,21,30);
        Content=view;
        StateChanged+=(_,_)=>view.Margin=WindowState==WindowState.Maximized?SystemParameters.WindowResizeBorderThickness:new Thickness(0);
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("Mở Umi Link",null,(_,_)=>ShowApp());
        menu.Items.Add("Thoát",null,(_,_)=>Quit());
        tray=new Forms.NotifyIcon {Icon=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),Text="Umi Link · Codex",Visible=true,ContextMenuStrip=menu};
        tray.DoubleClick+=(_,_)=>ShowApp();
        bridge=new Shell(store,Post,action=>Dispatcher.BeginInvoke(()=>WindowAction(action)));
        bridge.ScreenIndicator(notice=>Dispatcher.InvokeAsync<IDisposable?>(()=>{
            if(closed)return null;
            var indicator=new ScreenIndicator(notice);indicator.Show();
            return indicator.IsVisible?indicator:null;
        }).Task);
        menu.Items.Insert(1,new Forms.ToolStripMenuItem("Dừng chia sẻ màn hình PC",null,(_,_)=>bridge.StopScreen()));
        bridge.Video+=SendVideo;
        bridge.UpdateAvailable+=version=>Dispatcher.BeginInvoke(()=>{
            if(closed||IsActive&&IsVisible&&WindowState!=WindowState.Minimized)return;
            tray.Text=Json.Limit("Umi Link · Đã có phiên bản "+version,62);
        });
        Loaded+=async (_,_)=>{if(!booting){booting=true;await Boot();}};
        Closing+=(_,e)=>
        {
            if(!exit && bridge.Tray) {e.Cancel=true;bridge.HideScreen();Hide();return;}
            if(bridge.Active && MessageBox.Show(this,"Thoát Umi Link sẽ dừng tác vụ Codex do ứng dụng này chạy. Bạn vẫn muốn thoát?",
                "Tác vụ đang chạy",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)
            {exit=false;e.Cancel=true;}
        };
        Closed+=(_,_)=>{closed=true;tray.Visible=false;tray.Dispose();view.Dispose();bridge.Dispose();};
    }
    internal static bool StartHidden(bool background,bool show,bool paired)=>background||paired&&!show;
    internal void UpdateFailed()=>tray.Text="Umi Link · Chưa cập nhật được, mở ứng dụng để thử lại";
    internal void Start(bool background,bool show)
    {
        // Start all transports before the first window is requested. No
        // invisible WebView is created, focused or activated on tray startup.
        bridge.Start();
        if(!StartHidden(background,show,store.Current.Paired.Length>0))Show();
    }
    public void ShowApp()
    {
        if(closed)return;
        tray.Text="Umi Link · Codex";
        Show();if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;Activate();
    }
    private void Quit(){exit=true;Close();}
    private void WindowAction(string action)
    {
        if(closed)return;
        switch (action)
        {
            case "min":WindowState=WindowState.Minimized;break;
            case "max":WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;break;
            case "close":Close();break;
            case "quit":Quit();break;
            // Never pop a foreground window over other applications. Pending
            // requests are visible after the user explicitly opens the tray.
            case "pairing":tray.Text="Umi Link · Có yêu cầu ghép thiết bị";break;
            case "terminal":tray.Text="Umi Link · Có yêu cầu Terminal";break;
            case "access":tray.Text="Umi Link · Có yêu cầu cấp quyền";break;
            case "power":tray.Text="Umi Link · Có thao tác nguồn đang chờ";break;
        }
    }
    private async Task Boot()
    {
        try
        {
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(store.Dir,"WebView"));
            await view.EnsureCoreWebView2Async(env);
            var web=view.CoreWebView2;var settings=web.Settings;
            settings.AreDevToolsEnabled=false;
            settings.AreDefaultContextMenusEnabled=false;
            settings.AreBrowserAcceleratorKeysEnabled=false;
            settings.IsStatusBarEnabled=false;
            settings.IsZoomControlEnabled=false;
            settings.IsNonClientRegionSupportEnabled=true;
            settings.IsPasswordAutosaveEnabled=false;settings.IsGeneralAutofillEnabled=false;
            web.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
            web.WebResourceRequested+=(_,e)=>
            {
                var url=new Uri(e.Request.Uri);
                var path=url.AbsolutePath.TrimStart('/');
                if(path=="")path="index.html";
                if(path.StartsWith("media/",StringComparison.Ordinal)&&url.GetLeftPart(UriPartial.Authority)+"/"==Origin&&
                    e.Request.Method=="GET"&&url.Query==""&&url.Fragment==""){
                    var range=e.Request.Headers.Contains("Range")?e.Request.Headers.GetHeader("Range"):"";
                    if(bridge.Media.Get(path,range) is {} part){
                        e.Response=env.CreateWebResourceResponse(part.Body,part.Status,part.Reason,part.Headers);
                        return;
                    }
                }
                var stream=url.GetLeftPart(UriPartial.Authority)+"/"==Origin?
                    Assembly.GetExecutingAssembly().GetManifestResourceStream("www/"+path):null;
                if (stream==null) {e.Response=env.CreateWebResourceResponse(null,404,"Not Found","");return;}
                string mime=Path.GetExtension(path) switch
                {
                    ".html"=>"text/html; charset=utf-8",".js"=>"text/javascript; charset=utf-8",".css"=>"text/css; charset=utf-8",
                    ".svg"=>"image/svg+xml",".png"=>"image/png",".woff2"=>"font/woff2",_=>"application/octet-stream"
                };
                e.Response=env.CreateWebResourceResponse(stream,200,"OK","Content-Type: "+mime+"\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
            };
            web.PermissionRequested+=(_,e)=>{
                // The bundled QR scanner may request video only for this click.
                // This decision must never become a saved origin permission.
                e.State=CoreWebView2PermissionState.Deny;
                if(e.PermissionKind!=CoreWebView2PermissionKind.Camera||!e.IsUserInitiated||
                    !IsVisible||!IsActive||!bridge.CanScan||e.Uri!=Origin&&e.Uri!=Origin+"index.html")return;
                try{e.SavesInProfile=false;e.State=CoreWebView2PermissionState.Allow;}catch(NotImplementedException){}
            };
            IsVisibleChanged+=(_,_)=>{if(!IsVisible)Post(new{kind="stopCamera"});};
            StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)Post(new{kind="stopCamera"});};
            web.NewWindowRequested+=(_,e)=>e.Handled=true;
            web.NavigationStarting+=(_,e)=>{e.Cancel=e.Uri!=Origin && e.Uri!=Origin+"index.html";};
            web.WebMessageReceived+=async (_,e)=>
            {
                if(e.Source!=Origin && e.Source!=Origin+"index.html")return;
                try { using var doc=JsonDocument.Parse(e.WebMessageAsJson); ready=true; await bridge.Handle(doc.RootElement.Clone()); }
                catch(JsonException) {}
            };
            web.Navigate(Origin);
        }
        catch(Exception e)
        {
            MessageBox.Show("Không thể mở giao diện. Kiểm tra Edge WebView2 Runtime.\n"+Json.ShortError(e),"Umi Link");
            Quit();
        }
    }
    private void Post(object payload)
    {
        if(!ready || closed) return;
        var json=JsonSerializer.Serialize(payload,Json.Options);
        Dispatcher.BeginInvoke(()=>
        {
            if(!closed && ready) view.CoreWebView2?.PostWebMessageAsJson(json);
        });
    }
    private void SendVideo(byte[] bytes)
    {
        if(!ready||closed)return;
        if(Interlocked.Increment(ref framesWaiting)>7){Interlocked.Decrement(ref framesWaiting);return;}
        Dispatcher.BeginInvoke(()=>
        {
            try
            {
                if(closed||!ready||view.CoreWebView2==null)return;
                var web=view.CoreWebView2;
                using var buffer=web.Environment.CreateSharedBuffer((ulong)bytes.Length);
                using(var output=buffer.OpenStream())output.Write(bytes);
                web.PostSharedBufferToScript(buffer,CoreWebView2SharedBufferAccess.ReadOnly,"{\"type\":\"android\"}");
            }
            catch(Exception){ }
            finally{Interlocked.Decrement(ref framesWaiting);}
        });
    }
}
