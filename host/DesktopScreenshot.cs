using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace UmiLink;

// The phone requests one local save. There is no path, region, image or
// file handle in either direction. A fresh connection has a fresh ticket.
internal sealed class ShotTicket
{
    private string value="",access="";
    private long until,last=-1000;
    internal string Offer(string revision,long now)
    {
        if(value==""||access!=revision||now>=until){
            value=Json.Id();access=revision;
        }
        until=now+12_000;
        return value;
    }
    internal bool Take(string token,string revision,long now)
    {
        if(token.Length!=24||token!=value||revision!=access||now>=until)return false;
        value="";
        if(now-last<650)return false;
        last=now;return true;
    }
}

internal static class DesktopScreenshot
{
    [DllImport("shell32.dll",ExactSpelling=true)]
    private static extern int SHGetKnownFolderPath(in Guid folder,uint flags,nint token,out nint path);

    internal static string Folder()
    {
        // Respect the user's redirected Windows Screenshots folder, even if
        // this is the first image and the directory doesn't exist yet.
        var id=new Guid("b7bede81-df94-4682-a7d8-57a52620b86f");
        var hr=SHGetKnownFolderPath(id,0x4000,0,out var path);
        try{
            if(hr==0&&Marshal.PtrToStringUni(path) is string known&&Path.IsPathFullyQualified(known))return known;
        }finally{Marshal.FreeCoTaskMem(path);}
        var pictures=Environment.GetFolderPath(Environment.SpecialFolder.MyPictures,Environment.SpecialFolderOption.DoNotVerify);
        if(!Path.IsPathFullyQualified(pictures))throw new DirectoryNotFoundException();
        return Path.Combine(pictures,"Screenshots");
    }

    internal static bool Save(Func<Action,bool> authorized)
    {
        if(!CodexWindow.InteractiveDesktop())return false;
        var area=SystemInformation.VirtualScreen;
        return Render(area,Folder(),(graphics,rect)=>{
            // The manifest is PerMonitorV2. VirtualScreen can begin left of
            // or above the primary monitor, including on mixed-DPI desktops.
            graphics.CopyFromScreen(rect.Location,Point.Empty,rect.Size,CopyPixelOperation.SourceCopy);
        },action=>authorized(()=>{
            if(!CodexWindow.InteractiveDesktop()||area!=SystemInformation.VirtualScreen)
                throw new InvalidOperationException("Desktop changed.");
            action();
        }));
    }

    internal static bool Render(Rectangle area,string directory,Action<Graphics,Rectangle> copy,Func<Action,bool> authorized)
    {
        if(area.Width<=0||area.Height<=0||(long)area.Width*area.Height>64_000_000)return false;
        using var bitmap=new Bitmap(area.Width,area.Height,PixelFormat.Format24bppRgb);
        using(var graphics=Graphics.FromImage(bitmap)){
            if(!authorized(()=>copy(graphics,area)))return false;
        }
        // Encode outside the control lock. A device revoked during encoding
        // must not commit a file. Never replace an existing screenshot.
        using var png=new MemoryStream();
        bitmap.Save(png,ImageFormat.Png);
        var file=Path.Combine(directory,$"Umi Link {DateTime.Now:yyyy-MM-dd HH-mm-ss-fff} {Json.Id()[..6]}.png");
        var temp=file+".tmp";
        return authorized(()=>{
            Directory.CreateDirectory(directory);
            bool created=false;
            try{
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    created=true;png.WriteTo(output);output.Flush(true);
                }
                File.Move(temp,file);
                created=false;
            }finally{if(created)File.Delete(temp);}
        });
    }
}

internal sealed partial class LinkServer
{
    internal Func<Func<Action,bool>,bool> SaveScreenshot {get;init;}=DesktopScreenshot.Save;
    private int capturing;
    private bool CanCapture(Wire w,string revision)=>w.SupportsControls&&w.SupportsMonitor&&w.SupportsScreenshot&&
        w.AccessRevision==revision&&Allowed(w)&&storage.Current.Paired.Any(d=>d.Kid==w.Kid&&d.Screenshot);
    private void ScreenshotMessage(Wire w,JsonElement p)
    {
        var session=w.Monitor;
        var rid=p.Str("rid",81);
        if(!w.SupportsScreenshot||!w.SupportsControls||!Guid.TryParseExact(rid,"D",out _)||
           p.Str("scope",25)!=session.Scope||p.EnumerateObject().Any(k=>k.Name is not ("op" or "scope" or "rid" or "ticket")))return;
        void Reply(bool ok,string message){
            if(Allowed(w))w.Send(new{kind="monitorShotResult",scope=session.Scope,rid,ok,message});
        }
        var revision=w.AccessRevision;
        lock(session){
            if(!CanCapture(w,revision)||!session.Shot.Take(p.Str("ticket",25),revision,Environment.TickCount64)){
                Reply(false,"Kiểm tra lại quyền chụp và kết nối với PC.");return;
            }
        }
        if(Interlocked.CompareExchange(ref capturing,1,0)!=0){Reply(false,"PC đang lưu ảnh khác.");return;}
        try{
            bool Authorized(Action apply){
                lock(guard){
                    if(!CanCapture(w,revision))return false;
                    apply();return true;
                }
            }
            bool saved=SaveScreenshot(Authorized);
            Reply(saved,saved?"":"Chưa chụp được. Kiểm tra quyền và mở khóa PC.");
        }catch(Exception e)when(e is not OutOfMemoryException){
            Reply(false,"Chưa lưu được ảnh. Kiểm tra màn hình và thư mục Screenshots trên PC.");
        }finally{Volatile.Write(ref capturing,0);}
    }
}
