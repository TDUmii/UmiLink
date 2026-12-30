using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;

namespace UmiLink;

internal sealed class Shell : IDisposable
{
    private readonly Storage data;
    private readonly CodexEngine codex;
    private readonly LinkServer server;
    private readonly UsbTools usb;
    private readonly PhoneMirror mirror;
    private readonly AppUpdates updates;
    private readonly CockpitStats cockpit=new();
    private readonly Action<object> ui;
    private readonly Action<string> window;
    private readonly object sync=new();
    private readonly Queue<object> log=new();
    internal DesktopMedia Media {get;}=new();
    public bool Tray => data.Current.Minimize;
    public bool Active => codex.ActiveCount>0||codex.Delivering;
    internal void StopScreen()=>server.StopScreen();
    internal void ScreenIndicator(Func<LinkServer.ScreenNotice,Task<IDisposable?>> show)=>server.ShowScreenNotice=show;
    public bool CanScan=>server.PairOpen;
    public event Action<byte[]>? Video;
    public event Action<string>? UpdateAvailable;
    public void HideScreen(){Media.Close();ui(new{kind="mediaCleared"});if(server.Cast.Active)server.Cast.Stop("Cửa sổ PC đã đóng.");}
    public Shell(Storage storage,Action<object> post,Action<string> action)
    {
        data=storage;ui=post;window=action;
        codex=new(data);usb=new(data);server=new(data,codex){Yoga=usb.Yoga};mirror=new(data,usb);
        server.Terminal.Local+=ui;
        server.Terminal.Prompt+=()=>window("terminal");
        server.AccessPrompt+=()=>window("access");
        updates=new(data,ui,()=>Active||mirror.Busy||server.Cast.Active||server.SharingScreen||server.Power.Waiting||server.Terminal.Busy,()=>window("quit"));
        updates.Available+=version=>UpdateAvailable?.Invoke(version);
        mirror.Changed+=Local;mirror.Notice+=Toast;
        server.Cast.Changed+=Local;
        server.Cast.Frame+=bytes=>Video?.Invoke(bytes);
        cockpit.Personal=codex.ReadPersonalQuota;
        codex.QuotaChanged+=cockpit.Recheck;
        server.Quota=cockpit.View;
        cockpit.Updated+=p=>{ui(p);if(data.Current.ShareQuota)server.Broadcast(p);};
        codex.DesktopMonitoring=()=>server.Online;
        codex.ThreadJobUpdate+=(owner,msg)=>{if(owner==CodexEngine.WindowsOwner)ui(msg);else server.SendThreadJob(owner,msg);};
        codex.Broadcast+=payload=>{ui(payload);server.Broadcast(payload);};
        codex.AdminChanged+=Local;codex.Notice+=Log;
        server.Notify+=Log;server.Changed+=Local;server.Pairing+=()=>window("pairing");
        server.Power.Changed+=()=>{if(server.Power.Waiting)window("power");};
        usb.Changed+=Local;
    }
    public void Start()
    {
        server.Start();_=Task.Run(usb.Watch);_=Task.Run(codex.Start);_=Task.Run(cockpit.Watch);
        _=updates.Request("watch",false);
    }
    private void Log(string message)
    {
        lock(sync)
        {
            log.Enqueue(new {text=message,at=Json.Now});
            while(log.Count>12) log.Dequeue();
        }
        Local();
    }
    private void Local()
    {
        var s=data.Current;
        object[] entries;lock(sync) entries=log.Reverse().ToArray();
        ui(new {kind="local",name=s.Name,version=ReleaseManifest.Current,lan=s.Lan,usb=s.Usb,paused=s.Paused,minimize=s.Minimize,
            folders=s.Folders,library=s.Library,recent=codex.Recent,paired=s.Paired.Select(d=>new{d.Kid,d.Name,d.Added,d.Internet,d.Provisioned,d.Power,d.DesktopChat,d.Terminal,d.Audio,d.Screenshot,d.Screen,held=DeviceAccess.Held(d),registered=d.PowerKey!=""}).ToArray(),network=server.Info(),
            accessRequest=server.AccessRequest,
            remote=new{s.Internet,s.FixedHost,s.Locate,tunnel=server.Tunnel},power=server.Power.View(),device=usb.Info,yogaBound=usb.Yoga.Bound!=null,log=entries,
            mirror=mirror.View(),cast=server.Cast.View(),desktopQuestions=s.DesktopQuestions,shareQuota=s.ShareQuota,shareMonitor=s.ShareMonitor,
            shareNowPlaying=s.ShareNowPlaying,monitorDesign=DeskDesign.Safe(s.MonitorDesign)});
    }
    private void Toast(string message) => ui(new {kind="toast",message});
    public async Task Handle(JsonElement p)
    {
        var op=p.Str("op",32);
        try
        {
            switch(op)
            {
                case "ready": Local();ui(codex.State());ui(cockpit.View());server.Terminal.ReplayConsent();break;
                case "update":await updates.Request(p.Str("action",16),p.Is("value"),p.Str("version",24));break;
                case "mirror":await Task.Run(()=>mirror.Handle(p));break;
                case "castStart":server.StartCast(p);break;
                case "castCommand":server.Cast.Command(p);break;
                case "castStop":server.Cast.Stop();break;
                case "terminalPhone":server.RunOnPhone(p);break;
                case "terminalDecision":await server.Terminal.Decide(p.Str("ticket",80),p.Is("accept"));break;
                case "accessDecision":server.DecideAccess(p.Str("ticket",80),p.Is("accept"));break;
                case "mediaOpen":await Media.Open(p,codex,ui);break;
                case "mediaClose":Media.Close(p.Str("rid",80));break;
                case "openCodex":
                    if(Guid.TryParseExact(p.Str("thread",64),"D",out var thread))
                        Process.Start(new ProcessStartInfo("codex://threads/"+thread.ToString("D")){UseShellExecute=true});
                    else if(CodexWindow.Find() is { } windowRef) {windowRef.OpenByUser();windowRef.Dispose();}
                    else Process.Start(new ProcessStartInfo("codex://"){UseShellExecute=true});
                    break;
                case "window": window(p.Str("action",30));break;
                case "copy": Clipboard.SetText(p.Str("text",100000));Toast("Đã sao chép.");break;
                case "retry": await Task.Run(codex.Start);break;
                case "refreshProjects": await codex.UpdateRecent();Local();break;
                case "setting":
                    string key=p.Str("key",24);bool val=p.Is("value");
                    string label=Json.SafeName(p.Str("value",80));
                    if(key=="library")
                    {
                        await codex.UpdateAccess(()=>
                        {
                            if(!val&&codex.ActiveCount>0)throw new InvalidOperationException("Dừng tác vụ Umi Link trước khi tắt đồng bộ.");
                            data.Change(s=>s with {Library=val});
                        });
                        Local();break;
                    }
                    data.Change(s=>key switch
                    {
                        "name" when label!=""=>s with { Name=label },
                        "lan"=>s with {Lan=val},"usb"=>s with {Usb=val},
                        "paused"=>s with {Paused=val},"minimize"=>s with {Minimize=val},
                        "desktopQuestions"=>s with {DesktopQuestions=val},
                        "shareQuota"=>s with {ShareQuota=val},
                        "shareMonitor"=>s with {ShareMonitor=val},
                        "shareNowPlaying"=>s with {ShareNowPlaying=val},
                        _=>s
                    });
                    if(key=="desktopQuestions")codex.RefreshQuestions();
                    server.SettingsChanged();Local();break;
                case "devicePolicy":server.DevicePolicy(p.Str("kid",80),p.Str("key",22),p.Is("value"));break;
                case "cancelPower":server.Power.Cancel();break;
                case "retryTunnel":server.ApplyRemote(true);break;
                case "monitorDesign":
                    var design=DeskDesign.Parse(p.Get("design"));
                    data.Change(s=>s with{MonitorDesign=design});
                    server.SettingsChanged();Local();break;
                case "setupInternet":
                    server.SetupInternet(p.Str("kid",80),p.Values("alsoOnline").Select(id=>id.GetString()??"").ToArray());
                    Local();break;
                case "internet":
                    var fixedName=p.Str("fixedHost",300).Trim();
                    if(fixedName!="")fixedName=RouteDirectory.Domain(fixedName);
                    bool enable=p.Is("enabled");
                    data.Change(s=>s with {Internet=enable,FixedHost=fixedName,Locate=p.Is("locate")});
                    server.SettingsChanged();Local();break;
                case "permit":server.Permit(p.Is("value"));break;
                case "confirm":server.Confirm(p.Str("ticket",80),p.Is("accept"));break;
                case "forget":server.Forget(p.Str("kid",80));break;
                case "benchmark":server.Benchmark(p.Str("kid",80));break;
                case "dial":await server.Manual(p.Str("ip",32).Trim());break;
                case "pairFind":
                    try{await server.PairBy(p.Str("code",8),p.Str("qr",140));ui(new{kind="pairResult",rid=p.Str("rid",64)});}
                    catch(Exception ex)when(ex is InvalidOperationException or IOException){ui(new{kind="pairResult",rid=p.Str("rid",64),message=ex.Message});}
                    break;
                case "pairCancel":server.CancelFind();break;
                case "usbAction":
                    ui(new {kind="usbBusy",value=true});
                    try {
                        var cmd=p.Str("action",16);
                        if(cmd is "bindYoga" or "forgetYoga"){
                            await Task.Run(()=>usb.Yoga.Configure(cmd=="bindYoga"));
                            server.SettingsChanged();Local();
                            Toast(cmd=="bindYoga"?"Đã liên kết Yoga Book qua USB.":"Đã tắt điều khiển Yoga Book.");
                        }else{await Task.Run(()=>usb.Setup(cmd));Toast("Đã thực hiện xong.");}
                    }
                    finally {ui(new {kind="usbBusy",value=false});}
                    break;
                case "sdkLicense": Process.Start(new ProcessStartInfo("https://developer.android.com/studio/terms"){UseShellExecute=true});break;
                case "folder":
                    var id=p.Str("project",50);
                    var action=p.Str("action",40);
                    string path=p.Str("path",2048);
                    if(action=="pick")
                    {
                        var picker=new OpenFolderDialog{Title="Chọn thư mục chia sẻ với điện thoại",Multiselect=false};
                        if(picker.ShowDialog()!=true) return;
                        path=picker.FolderName;
                    }
                    if(action is "add" or "pick")
                    {
                        path=CodexEngine.Normalize(path);
                        if(!CodexEngine.IsLocal(path) || !Directory.Exists(path) || (action=="add" && !codex.Recent.Contains(path,StringComparer.OrdinalIgnoreCase)))
                            throw new InvalidOperationException("Vui lòng chọn một thư mục dự án cục bộ.");
                        if(data.Current.Folders.Any(f=>f.Path.Equals(path,StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("Thư mục đã có trong danh sách.");
                        var f=new Folder(Json.Id(),new DirectoryInfo(path).Name,path,false);
                        await codex.UpdateAccess(()=>
                        {
                            if(codex.BusyPath(path))throw new InvalidOperationException("Dừng tác vụ đang chạy trong thư mục trước khi thêm quyền.");
                            data.Change(s=>s with {Folders=s.Folders.Append(f).ToArray()});
                        });
                        Toast("Đã chia sẻ "+f.Name+" ở chế độ chỉ đọc.");
                    }
                    else if(action is "write" or "remove")
                    {
                        await codex.UpdateAccess(()=>
                        {
                            if(codex.Busy(id)) throw new InvalidOperationException("Hãy dừng tác vụ đang chạy trước khi thay đổi quyền.");
                            data.Change(s=>s with {Folders=action=="remove" ? s.Folders.Where(f=>f.Id!=id).ToArray()
                                : s.Folders.Select(f=>f.Id==id?f with {Write=p.Is("value")}:f).ToArray()});
                        });
                    }
                    else if(action=="open" && data.Current.Folders.FirstOrDefault(f=>f.Id==id) is { } folder)
                        Process.Start(new ProcessStartInfo(folder.Path){UseShellExecute=true,Verb="open"});
                    Local();break;
                default:await codex.Handle(p,ui,()=>true);break;
            }
        }
        catch(Exception e) {ui(new {kind="error",op,message=Json.ShortError(e)});}
    }
    public void Dispose(){Media.Close();updates.Dispose();server.Dispose();mirror.Dispose();cockpit.Dispose();usb.Dispose();codex.Dispose();data.Dispose();}
}
