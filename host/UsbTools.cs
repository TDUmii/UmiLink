using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;

namespace UmiLink;

internal sealed class UsbTools(Storage storage) : IDisposable
{
    private record Device(string Status,string Name,bool Installed,string Error="");
    private volatile Device device=new("waiting","",false);
    private readonly SemaphoreSlim exclusive=new(1,1);
    private readonly CancellationTokenSource stop=new();
    private const string Route="tcp:42761";
    private const string Package="vn.umi.codexlink";
    private bool routed;
    public event Action? Changed;
    public object Info => device;
    public string? PathToAdb()=>Adb();
    private void Set(Device next)
    {
        if(device==next) return;
        device=next;Changed?.Invoke();
    }
    private string? Adb()
    {
        var paths=new List<string>
        {
            Path.Combine(storage.Dir,"platform-tools","adb.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Android","Sdk","platform-tools","adb.exe")
        };
        foreach(var key in new[]{"ANDROID_SDK_ROOT","ANDROID_HOME"})
            if(Environment.GetEnvironmentVariable(key) is string dir) paths.Add(Path.Combine(dir,"platform-tools","adb.exe"));
        foreach(var dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';'))
            if(Path.IsPathFullyQualified(dir)) paths.Add(Path.Combine(dir,"adb.exe"));
        return paths.FirstOrDefault(File.Exists);
    }
    private async Task<string> Run(int seconds,params string[] args)
    {
        var exe=Adb() ?? throw new InvalidOperationException("Chưa tìm thấy Android Platform Tools.");
        ProcessStartInfo psi=new(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        psi.ArgumentList.Add("-d");
        foreach(var a in args) psi.ArgumentList.Add(a);
        using var process=Process.Start(psi) ?? throw new IOException("Không thể mở ADB.");
        var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        try {await process.WaitForExitAsync(timeout.Token);}
        catch(OperationCanceledException){try{process.Kill();}catch{} throw new TimeoutException("Điện thoại chưa phản hồi qua USB.");}
        var output=(await stdout).Trim();
        string err=(await stderr).Trim();
        if(process.ExitCode!=0) throw new IOException(err==""?output:err);
        return output;
    }
    private async Task Unroute()
    {
        if(!routed) return;
        routed=false;
        try {await Run(3,"reverse","--remove",Route);} catch {}
    }
    public async Task Watch()
    {
        while(!stop.IsCancellationRequested)
        {
            await exclusive.WaitAsync();
            try
            {
                if(!storage.Current.Usb || storage.Current.Paused)
                {
                    await Unroute(); Set(new("off","",false));
                }
                else if (Adb()==null) Set(new("missing","",false));
                else
                {
                    if(await Run(6,"get-state")!="device") throw new IOException("offline");
                    var list=await Run(4,"reverse","--list");
                    var route=list.Split('\n').FirstOrDefault(l=>l.Contains(" "+Route+" "));
                    if (route==null) {await Run(4,"reverse","--no-rebind",Route,Route);routed=true;}
                    else if (!route.Trim().EndsWith(" "+Route)) throw new IOException("Cổng USB đã được dùng.");
                    var name=device.Status=="ready"?device.Name:"";
                    if(name=="") name=Json.SafeName(await Run(5,"shell","getprop","ro.product.marketname"));
                    if(name=="") name=Json.SafeName(await Run(5,"shell","getprop","ro.product.model"));
                    bool installed;
                    try {installed=(await Run(5,"shell","pm","path",Package)).Contains("package:");}
                    catch {installed=false;}
                    Set(new("ready",name,installed));
                }
            }
            catch(Exception e)
            {
                var err=e.Message;
                if(err.Contains("unauthorized",StringComparison.OrdinalIgnoreCase)) Set(new("unauthorized","",false));
                else if(err.Contains("more than one",StringComparison.OrdinalIgnoreCase)) Set(new("multiple","",false));
                else if(err.Contains("Cổng USB")) Set(new("error","",false,err));
                else Set(new("absent","",false));
                routed=false;
            }
            finally{exclusive.Release();}
            await Task.Delay(device.Status=="ready"?4800:2600,stop.Token);
        }
    }
    internal static bool IsBundledApk(Stream file,string? expected)
    {
        if(expected is not {Length:64}||file.Length is <1 or >67108864)return false;
        return Convert.ToHexString(SHA256.HashData(file)).Equals(expected,StringComparison.OrdinalIgnoreCase);
    }
    public async Task Setup(string action)
    {
        await exclusive.WaitAsync();
        try
        {
            if(action=="tools")
            {
                using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(90)};
                var bytes=await http.GetByteArrayAsync("https://dl.google.com/android/repository/platform-tools_r37.0.4-win.zip");
                if(Convert.ToHexString(SHA256.HashData(bytes))!="03970B47FA3FA4115287C1ED1A47226BBEE4D7AF467ABF42B31DDCDBAC02722A")
                    throw new IOException("Gói Android SDK không khớp mã kiểm tra.");
                using var input=new MemoryStream(bytes);
                using var zip=new ZipArchive(input);
                string folder=Path.Combine(storage.Dir,"platform-tools");
                Directory.CreateDirectory(folder);
                foreach(var file in new[]{"adb.exe","AdbWinApi.dll","AdbWinUsbApi.dll","NOTICE.txt","source.properties"})
                    (zip.GetEntry("platform-tools/"+file) ?? throw new IOException("Thiếu "+file)).ExtractToFile(Path.Combine(folder,file),true);
                return;
            }
            if(action=="install")
            {
                string apk=Path.Combine(AppContext.BaseDirectory,"UmiLink.apk");
                if(!File.Exists(apk)) throw new IOException("Đặt UmiLink.apk cạnh UmiLink.exe rồi thử lại.");
                var expected=typeof(UsbTools).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute),false)
                    .Cast<System.Reflection.AssemblyMetadataAttribute>().SingleOrDefault(a=>a.Key=="UmiAndroidSha256")?.Value;
                using var package=File.Open(apk,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(!IsBundledApk(package,expected))throw new IOException("APK không khớp bản Windows. Hãy giải nén lại trọn gói Umi Link chính thức.");
                string result=await Run(150,"install","-r",apk);
                if(!result.Contains("Success")) throw new IOException("Hãy chấp nhận cài đặt trên điện thoại.");
            }
            if(action is "install" or "open") await Run(12,"shell","am","start","-n",Package+"/.MainActivity");
        }
        catch(Exception e) when(e.Message.Contains("USER_RESTRICTED") || e.Message.Contains("canceled",StringComparison.OrdinalIgnoreCase))
        {throw new IOException("Điện thoại từ chối cài qua USB. Bật Cài đặt qua USB hoặc mở tệp APK trực tiếp trên máy.");}
        finally{exclusive.Release();}
    }
    public void Dispose()
    {
        stop.Cancel();
        if(exclusive.Wait(700)) {try{Unroute().Wait(1000);}catch{}finally{exclusive.Release();}}
    }
}
