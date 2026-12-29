using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace UmiLink;

internal sealed class PhoneMirror(Storage data,UsbTools adb) : IDisposable
{
    private const string Version="5.2";
    private const string Hash="F5F70ED1F7FA09577F1B6D79743623BFD52F325C5E4D3C37EEC6771D8234E0FA";
    private const string BinaryHash="AB93971344FE2A46B50FD8417337ABE10C86E1FD1D8F9F585A7EDC9EF7B36C56";
    private const string Folder="scrcpy-win64-v"+Version;
    private string Dir=>Path.Combine(data.Dir,"mirror");
    private string Executable=>Path.Combine(Dir,Folder,"scrcpy.exe");
    private readonly SemaphoreSlim gate=new(1,1);
    private readonly CancellationTokenSource stop=new();
    private volatile Process? process;
    private volatile string state="idle",problem="",via="usb",selected="",quality="balance";
    private volatile bool readOnly,stopping;
    public event Action? Changed;
    public event Action<string>? Notice;
    private readonly object processLock=new();
    public bool Busy=>state is not ("idle" or "error");
    private bool Ready=>File.Exists(Executable);
    public object View()=>new {installed=Ready,version=Version,state,problem,via,readOnly,quality,
         wifi=selected!=""?selected.Split(':')[0]:""};
    private void Update(string status,string error=""){state=status;problem=error;Changed?.Invoke();}
    private async Task Download()
    {
        Update("downloading");
        Directory.CreateDirectory(Dir);
        using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(100)};
        var bytes=await http.GetByteArrayAsync("https://github.com/Genymobile/scrcpy/releases/download/v"+Version+"/"+Folder+".zip",stop.Token);
        if(Convert.ToHexString(SHA256.HashData(bytes))!=Hash)throw new IOException("Gói scrcpy không khớp mã kiểm tra của bản phát hành chính thức.");
        using var stream=new MemoryStream(bytes);
        using var archive=new ZipArchive(stream,ZipArchiveMode.Read);
        string destination=Path.Combine(Dir,Folder);
        Directory.CreateDirectory(destination);
        foreach(var entry in archive.Entries.Where(i=>i.Name!=""&&i.FullName==Folder+"/"+i.Name).OrderBy(i=>i.Name=="scrcpy.exe"))
            entry.ExtractToFile(Path.Combine(destination,entry.Name),true);
        if(!Ready)throw new IOException("Thiếu scrcpy.exe.");
    }
    private async Task<string> Adb(string[] args,string? input=null,int timeout=12)
    {
        var path=adb.PathToAdb()??throw new IOException("Tải Android Platform Tools ở mục Thiết bị → USB trước.");
        var psi=new ProcessStartInfo(path){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=input!=null};
        foreach(var a in args)psi.ArgumentList.Add(a);
        using var p=Process.Start(psi)!;
        var output=p.StandardOutput.ReadToEndAsync();var err=p.StandardError.ReadToEndAsync();
        if(input!=null){await p.StandardInput.WriteLineAsync(input);p.StandardInput.Close();}
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);deadline.CancelAfter(TimeSpan.FromSeconds(timeout));
        try{await p.WaitForExitAsync(deadline.Token);}catch{try{p.Kill();}catch{}throw new IOException("ADB không phản hồi. Hãy kiểm tra điện thoại.");}
        string result=(await output).Trim();
        await err;
        if(p.ExitCode!=0)throw new IOException("ADB không nhận được thiết bị. Mở khóa máy và kiểm tra quyền gỡ lỗi.");
        return result;
    }
    private static string Endpoint(string raw)
    {
        if(raw.Length>24||!IPEndPoint.TryParse(raw,out var dest)||dest.Port<1024||dest.Port==5555
            ||dest.ToString()!=raw||!LinkServer.Interfaces().Any(a=>a.Includes(dest.Address)&&!a.Broadcast.Equals(dest.Address)))
            throw new InvalidOperationException("Nhập địa chỉ IPv4 và cổng gỡ lỗi không dây hiển thị trên Android cùng mạng.");
        return dest.ToString();
    }
    public async Task Handle(JsonElement p)
    {
        var action=p.Str("action",32);
        if(action=="stop"){Stop();return;}
        if(!await gate.WaitAsync(0))return;
        try
        {
            if(action=="key")
            {
                if(state!="running"||readOnly)return;
                var key=p.Str("key",18) switch{"back"=>"4","home"=>"3","recents"=>"187","volumeUp"=>"24","volumeDown"=>"25","wake"=>"224",_=>""};
                if(key!="")await Adb(via=="usb"?["-d","shell","input","keyevent",key]:["-s",selected,"shell","input","keyevent",key]);
                return;
            }
            if(process is {HasExited:false})return;
            if(action=="pair")
            {
                var dest=Endpoint(p.Str("address",35).Trim());
                var pin=p.Str("code",12).Trim();
                if(!Regex.IsMatch(pin,"^[0-9]{6}$"))throw new InvalidOperationException("Mã ghép đôi Android phải có 6 chữ số.");
                Update("pairing");
                var response=await Adb(["pair",dest],pin,25);
                if(!response.Contains("Successfully paired",StringComparison.OrdinalIgnoreCase))throw new IOException("Ghép đôi chưa thành công. Kiểm tra mã và cổng ghép của Android.");
                Update("idle");Notice?.Invoke("Đã ghép ADB. Nhập cổng kết nối ở màn hình Gỡ lỗi không dây.");return;
            }
            if(action=="connect")
            {
                var dest=Endpoint(p.Str("address",35).Trim());Update("connecting");
                var response=await Adb(["connect",dest]);
                if(!response.Contains("connected to",StringComparison.OrdinalIgnoreCase)||await Adb(["-s",dest,"get-state"])!="device")
                    throw new IOException("Không kết nối được. Dùng cổng kết nối chính, khác cổng ghép đôi.");
                selected=dest;Update("idle");Notice?.Invoke("Đã kết nối ADB qua Wi-Fi.");return;
            }
            if(action=="disconnect")
            {
                if(selected!="")await Adb(["disconnect",selected]);
                selected="";Update("idle");return;
            }
            if(action=="download"){await Download();Update("idle");return;}
            if(action!="start")return;
            if(!Ready)await Download();
            if(Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(Executable,stop.Token)))!=BinaryHash)throw new IOException("Bản scrcpy đã thay đổi. Tải lại trước khi dùng.");
            var route=p.Str("via")=="wifi"?"wifi":"usb";
            if(route=="wifi"&&selected=="")throw new IOException("Hãy ghép gỡ lỗi không dây trước.");
            if(await Adb(route=="usb"?["-d","get-state"]:["-s",selected,"get-state"])!="device")
                throw new IOException("Điện thoại chưa sẵn sàng.");
            via=route;
            readOnly=p.Is("readOnly");quality=p.Str("quality") switch{"sharp"=>"sharp","eco"=>"eco",_=>"balance"};
            var (size,rate,fps)=quality switch {"sharp"=>(2460,"16M",60),"eco"=>(1024,"3M",30),_=>(1600,"8M",60)};
            var info=new ProcessStartInfo(Executable)
            {
                WorkingDirectory=Path.GetDirectoryName(Executable)!,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardError=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
            };
            info.Environment["ADB"]=adb.PathToAdb()!;
            info.ArgumentList.Add(via=="usb"?"--select-usb":"--serial="+selected);
            var caption="Umi Link · Android"+(readOnly?" · Chỉ xem":"");
            foreach(var a in new[]{"--window-title="+caption,"--video-codec=h264","--video-buffer=0","--no-audio","--no-clipboard-autosync",
                "--max-fps="+fps,"--max-size="+size,"--video-bit-rate="+rate,"--window-height=750","--no-power-on"})info.ArgumentList.Add(a);
            if(readOnly)info.ArgumentList.Add("--no-control");
            Update("starting");stopping=false;
            var child=new Process{StartInfo=info};
            child.ErrorDataReceived+=(_,e)=>
            {
                if(e.Data is not string line)return;
                if(line.Contains("INJECT_EVENTS")||line.Contains("Injecting input events"))
                    Update("running","Xiaomi đang chặn thao tác. Kiểm tra Gỡ lỗi USB (Cài đặt bảo mật) trên điện thoại.");
            };
            if(!child.Start())throw new IOException("Không mở được scrcpy.");
            lock(processLock)process=child;
            child.BeginErrorReadLine();_=child.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
            _=Observe(child);
        }
        catch(Exception e){Update("error",Json.ShortError(e));}
        finally{gate.Release();}
    }
    private async Task Observe(Process child)
    {
        try
        {
            var wait=Stopwatch.StartNew();bool shown=false;
            while(!child.HasExited&&!stop.IsCancellationRequested&&wait.ElapsedMilliseconds<18000)
            {
                child.Refresh();
                if(child.MainWindowHandle!=0){shown=true;Update("running");break;}
                await Task.Delay(180);
            }
            if(!shown&&!child.HasExited&&!stop.IsCancellationRequested){try{child.Kill();}catch{}}
            await child.WaitForExitAsync();
            if(process==child)
            {
                lock(processLock)process=null;
                if(stopping||shown&&child.ExitCode==0)Update("idle");
                else Update("error","Phiên xem đã ngắt. Kiểm tra cáp, quyền gỡ lỗi và màn hình điện thoại.");
            }
        }
        catch{if(!stop.IsCancellationRequested)Update("error","Kết nối với màn hình điện thoại bị gián đoạn.");}
        finally{child.Dispose();}
    }
    private void Stop()
    {
        stopping=true;
        lock(processLock)
        {
            var child=process;
            if(child==null)return;
            try
            {
                if(!child.HasExited&&!child.CloseMainWindow())child.Kill();
                _=Task.Run(async()=>{await Task.Delay(2200);try{if(process==child&&!child.HasExited)child.Kill();}catch{}});
            }catch{}
        }
    }
    public void Dispose()
    {
        stop.Cancel();Stop();
        try{var p=process;if(p!=null&&!p.WaitForExit(1200))p.Kill();}catch{}
    }
}
