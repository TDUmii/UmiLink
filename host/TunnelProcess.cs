using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace UmiLink;

// The connector is not installed as a service. Windows kills this one child
// if the owning Umi Link process exits unexpectedly.
internal sealed class TunnelProcess : IDisposable
{
    internal const string Version="2026.12.2";
    internal const string Sha="6957105ACAF646BD45A85F651057BDE93738A7124DC41D6324F8ABFE530A7264";
    private const string Binary="cloudflared-windows-amd64.exe";
    private readonly Process process;
    private readonly SafeFileHandle job;
    private readonly TaskCompletionSource<string> address=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource connected=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int closed;
    [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
    private static extern SafeFileHandle CreateJobObject(IntPtr attributes,string? name);
    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool SetInformationJobObject(SafeFileHandle job,int type,IntPtr info,uint length);
    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle job,IntPtr process);
    public static string PathFor(string dir)=>Path.Combine(dir,"tunnel","cloudflared-"+Version+".exe");
    public static async Task<string> Ensure(string dir,CancellationToken stop)
    {
        var path=PathFor(dir);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if(File.Exists(path)){
            await using var file=File.OpenRead(path);
            if(Convert.ToHexString(await SHA256.HashDataAsync(file,stop))==Sha)return path;
        }
        var temp=path+"."+Guid.NewGuid().ToString("N")+".part";
        try{
            using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(140),MaxResponseContentBufferSize=64000000};
            using var response=await http.GetAsync($"https://github.com/cloudflare/cloudflared/releases/download/{Version}/{Binary}",stop);
            response.EnsureSuccessStatusCode();
            var bytes=await response.Content.ReadAsByteArrayAsync(stop);
            if(Convert.ToHexString(SHA256.HashData(bytes))!=Sha)throw new InvalidDataException("Sai mã kiểm tra cloudflared.");
            await File.WriteAllBytesAsync(temp,bytes,stop);
            stop.ThrowIfCancellationRequested();
            File.Move(temp,path,true);
            return path;
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public TunnelProcess(string path,int port)
    {
        if(!Environment.Is64BitProcess)throw new PlatformNotSupportedException();
        job=CreateJobObject(IntPtr.Zero,null);
        var limits=Marshal.AllocHGlobal(144);
        try{
            // JOBOBJECT_EXTENDED_LIMIT_INFORMATION, Windows x64.
            Marshal.Copy(new byte[144],0,limits,144);Marshal.WriteInt32(limits,16,0x2000);
            if(job.IsInvalid||!SetInformationJobObject(job,9,limits,144))throw new Win32Exception();
        }
        catch{job.Dispose();throw;}
        finally{Marshal.FreeHGlobal(limits);}
        var dir=Path.GetDirectoryName(path)!;
        var config=Path.Combine(dir,"umi-quick.yml");
        File.WriteAllText(config,"# Umi Link. The origin is supplied by the application.\n");
        var info=new ProcessStartInfo(path){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,
            RedirectStandardError=true,WorkingDirectory=dir
        };
        foreach(string key in info.Environment.Keys.Where(k=>k.StartsWith("TUNNEL_",StringComparison.OrdinalIgnoreCase)||
            k.StartsWith("CLOUDFLARED_",StringComparison.OrdinalIgnoreCase)).ToArray())info.Environment.Remove(key);
        foreach(var arg in new[]{"tunnel","--config",config,"--no-autoupdate","--metrics","127.0.0.1:0",
            "--protocol","http2","--url","tcp://127.0.0.1:"+port})info.ArgumentList.Add(arg);
        process=new Process{StartInfo=info};
        try{
            using var lease=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(Convert.ToHexString(SHA256.HashData(lease))!=Sha)throw new InvalidDataException();
            process.OutputDataReceived+=Read;process.ErrorDataReceived+=Read;
            if(!process.Start()||!AssignProcessToJobObject(job,process.Handle))throw new Win32Exception();
            process.BeginOutputReadLine();process.BeginErrorReadLine();
        }
        catch{Dispose();throw;}
    }
    private void Read(object sender,DataReceivedEventArgs e)
    {
        var line=e.Data;
        if(line==null||line.Length>4000)return;
        // Never forward raw connector logs to the UI or to disk.
        var match=System.Text.RegularExpressions.Regex.Match(line,@"https://([a-z0-9-]{7,63}\.trycloudflare\.com)(?:\s|/|$)");
        if(match.Success)address.TrySetResult(match.Groups[1].Value);
        if(line.Contains("Registered tunnel connection",StringComparison.OrdinalIgnoreCase))connected.TrySetResult();
    }
    public async Task<string> Ready(CancellationToken stop)
    {
        var both=Task.WhenAll(address.Task,connected.Task);
        var exited=process.WaitForExitAsync(stop);
        if(await Task.WhenAny(both,exited).WaitAsync(TimeSpan.FromSeconds(65),stop)!=both)throw new IOException("Đường hầm đã dừng.");
        return RouteDirectory.Domain(await address.Task);
    }
    public Task Exited(CancellationToken stop)=>process.WaitForExitAsync(stop);
    public void Dispose()
    {
        if(Interlocked.Exchange(ref closed,1)!=0)return;
        job.Dispose();
        try{if(!process.HasExited){process.Kill();process.WaitForExit(1500);}}catch{}
        process.Dispose();
    }
}
