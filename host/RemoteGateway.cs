using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;

namespace UmiLink;

internal interface IRemoteGateway : IDisposable
{
    bool Enabled{get;}
    string Host{get;}
    event Action? Changed;
    void Apply(bool restart=false);
    object View();
}

internal sealed class RemoteGateway(Storage data,Func<TcpClient,CancellationToken,Task> admit,Func<bool>? connected=null) : IRemoteGateway
{
    public const int ManagedPort=42764;
    private readonly object gate=new();
    private readonly SemaphoreSlim handshakes=new(5);
    private CancellationTokenSource? running;
    private TunnelProcess? child;
    private TcpListener? listener;
    private string settings="",members="";
    private readonly SemaphoreSlim republish=new(0,1);
    private volatile string domain="",phase="off",problem="",directory="off";
    private volatile Probe? probe;
    private sealed record Probe(byte[] Payload,TaskCompletionSource Heard);
    private bool disposed;
    public event Action? Changed;
    public bool Enabled=>!disposed&&ShouldRun(data.Current)&&running is {IsCancellationRequested:false};
    internal static bool ShouldRun(Prefs p)=>p.Internet&&!p.Paused&&p.Paired.Any(d=>d.Internet&&d.Provisioned&&InternetProof.ValidKey(d.InternetKey));
    public string Host=>Enabled?domain:"";
    public object View()=>new {phase,problem,directory,domain=Host,managedPort=ManagedPort};
    private void Status(CancellationToken token,string next,string message="",string? target=null,string? lookup=null)
    {
        lock(gate){
            if(disposed||running?.Token!=token||token.IsCancellationRequested)return;
            if(phase==next&&message==problem&&(target==null||domain==target)&&(lookup==null||directory==lookup))return;
            phase=next;problem=message;
            if(target!=null)domain=target;
            if(lookup!=null)directory=lookup;
        }
        Changed?.Invoke();
    }
    public void Apply(bool restart=false)
    {
        lock(gate){
            if(disposed)return;
            var p=data.Current;
            var state=ShouldRun(p)?p.FixedHost+"|"+p.Locate:"";
            var phones=string.Join(",",p.Paired.Where(t=>t.Internet&&t.Provisioned).Select(t=>t.Kid).Order());
            if(state==settings&&!restart){
                // Changing one peer's access must not tear down another phone's live tunnel.
                if(phones!=members&&state!=""&&p.Locate&&p.FixedHost==""&&republish.CurrentCount==0)
                    republish.Release();
                members=phones;
                return;
            }
            settings=state;members=phones;StopLocked();
            republish.Wait(0);
            if(state.Length>0){
                phase="starting";
                var cancel=running=new CancellationTokenSource();
                var token=cancel.Token;
                _=Task.Run(async()=>{try{await Run(p.FixedHost,token);}catch(OperationCanceledException){}finally{cancel.Dispose();}});
            }
        }
        Changed?.Invoke();
    }
    private async Task Run(string configured,CancellationToken token)
    {
        bool managed=configured.Length!=0;
        int backoff=4;
        while(!token.IsCancellationRequested){
            using var instance=CancellationTokenSource.CreateLinkedTokenSource(token);
            var stop=instance.Token;
            TcpListener? service=null;TunnelProcess? connector=null;
            long launched=Environment.TickCount64;
            try{
                string path="";
                if(!managed){
                    Status(token,File.Exists(TunnelProcess.PathFor(data.Dir))?"starting":"download",target:"",lookup:"off");
                    path=await TunnelProcess.Ensure(data.Dir,stop);
                }
                stop.ThrowIfCancellationRequested();
                string address;
                lock(gate){
                    stop.ThrowIfCancellationRequested();
                    service=new TcpListener(IPAddress.Loopback,managed?ManagedPort:0);
                    service.ExclusiveAddressUse=true;
                    service.Start(12);listener=service;
                    if(!managed)connector=child=new TunnelProcess(path,((IPEndPoint)service.LocalEndpoint).Port);
                }
                var accept=Accept(service,stop);
                address=managed?RouteDirectory.Domain(configured):await connector!.Ready(stop);
                Status(token,"checking",target:address,lookup:!managed&&data.Current.Locate?"syncing":"off");
                var exited=connector?.Exited(stop)??Task.Delay(Timeout.Infinite,stop);
                var refresh=Announce(address,managed,token,stop);
                var monitor=Monitor(address,managed,token,stop);
                var ended=await Task.WhenAny(accept,exited,refresh,monitor);
                await ended;
                if(!stop.IsCancellationRequested)throw new IOException();
            }
            catch(OperationCanceledException)when(stop.IsCancellationRequested){return;}
            catch(Exception ex){
                Status(token,"retry",Failure(ex,managed),target:"",lookup:"off");
            }
            finally{
                instance.Cancel();
                lock(gate){
                    if(listener==service)listener=null;
                    if(child==connector)child=null;
                    connector?.Dispose();service?.Stop();
                }
            }
            // Failures hours apart should not inherit the startup penalty.
            if(Environment.TickCount64-launched>120_000)backoff=4;
            await Task.Delay(TimeSpan.FromSeconds(backoff),token);backoff=Math.Min(45,backoff*2);
        }
    }
    // Only local, actionable hints. Raw connector logs and exception details
    // may contain the public address or a private Windows path.
    internal static string Failure(Exception ex,bool managed)=>ex switch{
        SocketException socket when socket.SocketErrorCode==SocketError.AddressAlreadyInUse=>"Cổng nội bộ đang bận. Đóng bản Umi Link khác rồi thử lại.",
        InvalidDataException=>"Tệp đường hầm không khớp bản phát hành. Kiểm tra cập nhật Umi Link.",
        UnauthorizedAccessException=>"Windows chưa cho phép lưu hoặc mở chương trình đường hầm.",
        System.Net.Http.HttpRequestException=>"Chưa tải được Cloudflare Tunnel. Kiểm tra mạng và quyền truy cập GitHub.",
        System.ComponentModel.Win32Exception=>"Windows chưa khởi động được Cloudflare Tunnel. Kiểm tra chính sách ứng dụng của PC.",
        _ when managed=>"Kiểm tra đường hầm và tên miền riêng. Umi Link sẽ thử lại.",
        _=>"Chưa kết nối được Cloudflare. Kiểm tra Internet và kết nối đi ra TCP 7844. Umi Link sẽ thử lại."
    };
    private async Task Announce(string address,bool managed,CancellationToken token,CancellationToken stop)
    {
        if(managed||!data.Current.Locate){await Task.Delay(Timeout.Infinite,stop);return;}
        int failures=0;
        while(!stop.IsCancellationRequested){
            var enabled=data.Current.Paired.Where(t=>t.Internet&&t.Provisioned&&RouteDirectory.Valid(t.Rendezvous)).ToArray();
            bool ok=enabled.Length>0;
            foreach(var peer in enabled){
                stop.ThrowIfCancellationRequested();
                ok&=await RouteDirectory.Publish(peer.Rendezvous,data.Key,peer.Kid,address,stop);
            }
            lock(gate){
                if(stop.IsCancellationRequested||token.IsCancellationRequested||running?.Token!=token)return;
                directory=ok?"synced":"error";
            }
            Changed?.Invoke();
            failures=ok?0:Math.Min(5,failures+1);
            await republish.WaitAsync(TimeSpan.FromSeconds(ok?7200:Math.Min(180,6*(1<<failures))),stop);
        }
    }
    internal static bool RenewTunnel(bool managed,bool canAnnounce,bool connected,bool verified,int failures,long elapsed)
    {
        if(managed||connected||failures<3)return false;
        // Allow initial DNS propagation. Shorten recovery only when phones
        // can discover the replacement through the encrypted directory.
        return elapsed>=(canAnnounce?(verified?90_000:300_000):(verified?300_000:1_500_000));
    }
    // A successful connector log is not sufficient. The public WSS route must
    // deliver an unpredictable loopback test payload to this exact listener.
    private async Task Monitor(string address,bool managed,CancellationToken token,CancellationToken stop)
    {
        int failures=0;
        long lastOk=Environment.TickCount64;
        bool verified=false;
        while(!stop.IsCancellationRequested){
            // The authenticated wire already checks liveness every 1.8 s.
            if(connected?.Invoke()==true){
                failures=0;verified=true;lastOk=Environment.TickCount64;Status(token,"ready");
                await Task.Delay(15_000,stop);continue;
            }
            var health=new Probe(RandomNumberGenerator.GetBytes(33),new(TaskCreationOptions.RunContinuationsAsynchronously));
            health.Payload[0]=0;
            try{
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop);
                timeout.CancelAfter(11000);
                using var ws=new ClientWebSocket();
                ws.Options.KeepAliveInterval=TimeSpan.FromSeconds(15);
                probe=health;
                await ws.ConnectAsync(new Uri("wss://"+address+"/umi/v1"),timeout.Token);
                await ws.SendAsync(health.Payload.AsMemory(),WebSocketMessageType.Binary,true,timeout.Token);
                await health.Heard.Task.WaitAsync(timeout.Token);
                failures=0;verified=true;lastOk=Environment.TickCount64;Status(token,"ready");
            }
            catch(Exception) when(!stop.IsCancellationRequested){
                if(connected?.Invoke()==true){
                    failures=0;verified=true;lastOk=Environment.TickCount64;Status(token,"ready");
                }else{
                    failures++;
                    // Allow the initial DNS record to propagate. A previously healthy
                    // endpoint that disappears is replaced earlier, but only if idle.
                    bool discoverable=data.Current.Locate&&directory=="synced";
                    if(RenewTunnel(managed,discoverable,connected?.Invoke()==true,verified,failures,Environment.TickCount64-lastOk))
                        throw new IOException();
                    Status(token,"checking",managed?"Kiểm tra tuyến TCP của tên miền.":failures>2?
                        (verified?"Đang kết nối lại.":"Đang chờ tên miền hoạt động."):"");
                }
            }
            finally{Interlocked.CompareExchange(ref probe,null,health);}
            await Task.Delay(TimeSpan.FromSeconds(failures==0?60:failures<=3?9:20),stop);
        }
    }
    private async Task Accept(TcpListener server,CancellationToken stop)
    {
        while(!stop.IsCancellationRequested){
            var socket=await server.AcceptTcpClientAsync(stop);
            if(!handshakes.Wait(0)){socket.Dispose();continue;}
            _=Handle(socket,stop);
        }
    }
    private async Task Handle(TcpClient socket,CancellationToken stop)
    {
        bool released=false;
        using(socket)
        using(stop.Register(socket.Dispose)){
            try{
                using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop);
                limit.CancelAfter(4700);
                var first=new byte[1];
                if(await socket.Client.ReceiveAsync(first.AsMemory(),SocketFlags.Peek,limit.Token)!=1)return;
                if(first[0]==0){
                    if(probe is not {} current)return;
                    var reply=new byte[current.Payload.Length];
                    await socket.GetStream().ReadExactlyAsync(reply,limit.Token);
                    if(CryptographicOperations.FixedTimeEquals(reply,current.Payload))current.Heard.TrySetResult();
                    return;
                }
                if(first[0]!=0x16||!Enabled)return;
                handshakes.Release();released=true;
                await admit(socket,stop);
            }catch(Exception e)when(e is OperationCanceledException or IOException or ObjectDisposedException or SocketException){}
            finally{if(!released)handshakes.Release();}
        }
    }
    private void StopLocked()
    {
        var source=running;running=null;
        source?.Cancel();
        listener?.Stop();listener=null;
        child?.Dispose();child=null;
        probe=null;domain="";phase="off";directory="off";problem="";
    }
    public void Dispose(){lock(gate){disposed=true;StopLocked();}}
}
