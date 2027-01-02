using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;

namespace UmiLink;

internal sealed class AppUpdates(Storage store,Action<object> post,Func<bool> busy,Action quit) : IDisposable
{
    private readonly CancellationTokenSource stop=new();
    private readonly object gate=new();
    private int occupied,watching;
    private bool notice;
    private long lastAttempt;
    internal const long Interval=2*60*60*1000L;
    internal event Action<string>? Available;
    // lastAttempt belongs to this process. A cold start must check even when
    // the previous process successfully checked only a few minutes ago.
    internal static bool Due(Prefs prefs,long now,long attempt) =>
        prefs.CheckUpdates && (attempt<=0 || attempt>now || now-attempt>=Interval);
    internal static bool Announce(Prefs prefs,int code) =>
        prefs.CheckUpdates && code>ReleaseManifest.CurrentCode && code!=prefs.SkippedVersion;
    private async Task Monitor()
    {
        try{
            do{
                if(Due(store.Current,Json.Now,Interlocked.Read(ref lastAttempt)))await Request("background",false);
                // Re-evaluate on wake and after a manual check. Never run a
                // backlog of missed checks, or interrupt a staged update.
                long remaining=Interval-(Json.Now-Interlocked.Read(ref lastAttempt));
                await Task.Delay(remaining is >0 and <60000?(int)remaining:60000,stop.Token);
            }while(!stop.IsCancellationRequested);
        }catch(OperationCanceledException)when(stop.IsCancellationRequested){}
    }
    private byte[]? signed;
    private ReleaseManifest? release;
    private string phase="idle",error="",staging="";
    private int progress;
    private long checkedAt;
    private void State(string status,string message="",int percent=0)
    {
        lock(gate){phase=status;error=message;progress=percent;if(status!="available")notice=false;Publish();}
    }
    private void Publish()
    {
        lock(gate)post(new{kind="appUpdate",current=ReleaseManifest.Current,auto=store.Current.CheckUpdates,
            phase,message=error,progress,latest=release?.Version??"",size=release?.Windows.Size??0,checkedAt,notice,
            skipped=release!=null&&release.Code==store.Current.SkippedVersion});
    }
    public async Task Request(string action,bool auto,string version="")
    {
        if(stop.IsCancellationRequested)return;
        if(action=="auto"){
            store.Change(s=>s with{CheckUpdates=auto});
            lock(gate){if(!auto)notice=false;Publish();}
            if(auto&&Due(store.Current,Json.Now,Interlocked.Read(ref lastAttempt)))await Request("background",false);
            return;
        }
        if(action=="watch"){
            Publish();
            if(Interlocked.Exchange(ref watching,1)==0)_=Monitor();
            return;
        }
        if(action is "skip" or "unskip" or "later"){
            lock(gate){
                if(phase!="available"||release==null||version!=release.Version||release.Code<=ReleaseManifest.CurrentCode)return;
                if(action!="later")store.Change(p=>p with{SkippedVersion=action=="skip"?release.Code:0});
                notice=false;
                Publish();
            }
            return;
        }
        if(action=="open"){
            Process.Start(new ProcessStartInfo(ReleaseManifest.Releases+"/latest"){UseShellExecute=true});return;
        }
        if(action is not ("check" or "background" or "download" or "apply")||Interlocked.Exchange(ref occupied,1)!=0)return;
        try{
            await Task.Run(async()=>{
                if(action=="background"){
                    lock(gate)if(phase is "checking" or "downloading" or "verifying" or "ready" or "installing"||
                        !Due(store.Current,Json.Now,Interlocked.Read(ref lastAttempt)))return;
                    await Check(true);
                }
                else if(action=="check"&&phase!="ready")await Check(false);
                else if(action=="download"&&phase=="available"&&release?.Code>ReleaseManifest.CurrentCode&&signed!=null)await Download(release,signed);
                else if(action=="apply"&&phase=="ready"&&release?.Code>ReleaseManifest.CurrentCode&&staging!=""){
                    if(busy()){State("ready","Hãy đợi tác vụ Codex hoặc lệnh nguồn kết thúc.",100);return;}
                    State("installing");
                    await UpdateInstaller.Prepare(staging,busy,stop.Token);
                    quit();
                }
            });
        }
        catch(OperationCanceledException)when(stop.IsCancellationRequested){}
        catch(Exception ex){
            string message=ex switch{
                HttpRequestException or OperationCanceledException=>"Chưa thể kết nối GitHub. Hãy thử lại sau.",
                CryptographicException or InvalidDataException or JsonException or FormatException or KeyNotFoundException=>"Không xác minh được bản phát hành. Đã chặn cập nhật.",
                UnauthorizedAccessException=>"Thư mục ứng dụng không cho phép ghi. Hãy tải bộ cài từ GitHub.",
                _=>action=="apply"?"Không thể thay thế ứng dụng. Bản đang dùng vẫn được giữ nguyên.":"Không thể hoàn tất. Hãy kiểm tra mạng và dung lượng trống."
            };
            State("error",message);
        }finally{Interlocked.Exchange(ref occupied,0);}
    }
    private async Task Check(bool automatic)
    {
        Interlocked.Exchange(ref lastAttempt,Json.Now);
        lock(gate){release=null;signed=null;}
        State("checking");
        using var output=new MemoryStream();
        await Fetch(ReleaseManifest.Latest,output,ReleaseManifest.Limit,null,stop.Token);
        var bytes=output.ToArray();
        var parsed=ReleaseManifest.Verify(bytes);
        if(parsed.Code<ReleaseManifest.CurrentCode)throw new InvalidDataException();
        checkedAt=Json.Now;
        bool fresh;
        lock(gate){
            release=parsed;signed=bytes;
            if(store.Current.CheckUpdates)store.Change(s=>s with{LastUpdateCheck=checkedAt,
                SkippedVersion=s.SkippedVersion<=ReleaseManifest.CurrentCode?0:s.SkippedVersion});
            fresh=notice=automatic&&Announce(store.Current,parsed.Code);
            State(parsed.Code>ReleaseManifest.CurrentCode?"available":"current");
        }
        if(fresh)Available?.Invoke(parsed.Version);
    }
    private async Task Download(ReleaseManifest update,byte[] envelope)
    {
        if(ReleaseManifest.Verify(envelope)!=update)throw new InvalidDataException();
        State("downloading");
        var dir=UpdateInstaller.CreateStaging(store.Dir);
        try{
            await File.WriteAllBytesAsync(Path.Combine(dir,"release.json"),envelope,stop.Token);
            using(var file=new FileStream(Path.Combine(dir,"package.zip"),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                int last=-1;
                await Fetch(update.Download,file,update.Windows.Size,n=>{
                    int percent=(int)(100*n/update.Windows.Size);
                    if(percent!=last){last=percent;State("downloading","",percent);}
                },stop.Token);
                State("verifying");
                update.Windows.Verify(file);
            }
            staging=dir;
            State("ready","",100);
        }catch{UpdateInstaller.CleanDownload(dir);throw;}
    }
    internal static bool Trusted(Uri uri)=>uri.IsAbsoluteUri&&uri.Scheme=="https"&&uri.IsDefaultPort&&uri.UserInfo==""&&uri.Fragment==""&&
        uri.IdnHost is "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com";
    internal static async Task Fetch(string url,Stream target,long limit,Action<long>? progress,CancellationToken stop)
    {
        using var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false,AutomaticDecompression=DecompressionMethods.None};
        using var http=new HttpClient(handler){Timeout=Timeout.InfiniteTimeSpan};
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(progress==null?25:240));
        http.DefaultRequestHeaders.UserAgent.ParseAdd("UmiLink-Updater/1");
        http.DefaultRequestHeaders.CacheControl=new(){NoCache=true};
        Uri current=new(url);
        for(int i=0;i<6;i++){
            if(!Trusted(current))throw new InvalidDataException();
            using var response=await http.GetAsync(current,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
            if((int)response.StatusCode is 301 or 302 or 303 or 307 or 308){
                current=new Uri(current,response.Headers.Location??throw new InvalidDataException());
                continue;
            }
            response.EnsureSuccessStatusCode();
            if(response.StatusCode!=HttpStatusCode.OK||response.Content.Headers.ContentLength>limit)throw new InvalidDataException();
            await using var input=await response.Content.ReadAsStreamAsync(timeout.Token);
            byte[] buffer=new byte[65536];long count=0;
            for(;;){
                int n=await input.ReadAsync(buffer.AsMemory(),timeout.Token);
                if(n==0)break;
                if((count+=n)>limit)throw new InvalidDataException();
                await target.WriteAsync(buffer.AsMemory(0,n),timeout.Token);
                progress?.Invoke(count);
            }
            return;
        }
        throw new InvalidDataException();
    }
    public void Dispose()=>stop.Cancel();
}
