using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace UmiLink;

internal sealed partial class LinkServer(Storage storage, CodexEngine engine, PowerControl? powerControl=null, IRemoteGateway? transport=null) : IDisposable
{
    public const int UsbPort=42761;
    public const int BeaconPort=42762;
    public const int PhonePort=42763;
    internal record Adapter(IPAddress Ip, IPAddress Mask, IPAddress Broadcast, string Name)
    {
        public bool Includes(IPAddress other) => other.AddressFamily==AddressFamily.InterNetwork && !other.Equals(Ip)
            && other.GetAddressBytes().Zip(Ip.GetAddressBytes()).Zip(Mask.GetAddressBytes())
            .All(pair=>((pair.First.First ^ pair.First.Second) & pair.Second)==0);
    }
    internal record Pair(string Ticket, string Name, string Code,string Via,string Kid,long Expires,TaskCompletionSource<bool> Tcs)
    {
        public readonly CancellationTokenSource Cancel=new();
        public void Deny(){if(!Tcs.TrySetResult(false))Cancel.Cancel();}
    }
    private readonly CancellationTokenSource exit = new();
    private readonly ConcurrentDictionary<string, Wire> peers = new();
    private readonly ConcurrentDictionary<string, byte> dialing = new();
    private readonly SemaphoreSlim slots=new(8,8);
    private readonly SemaphoreSlim internetSlots=new(4,4);
    private IRemoteGateway? gateway=transport;
    public readonly PowerControl Power=powerControl??new(WindowsPower.Execute);
    public object? Tunnel=>gateway?.View();
    public void ApplyRemote(bool restart=false){gateway?.Apply(restart);}
    private bool HasPower(Wire w)=>Allowed(w)&&storage.Current.Paired.Any(d=>d.Kid==w.Kid&&d.Power);
    private bool Eligible(Wire w,string action)=>HasPower(w)&&(action=="lock"||engine.ActiveCount==0&&!engine.Delivering);
    private bool CanUseInternet(string key)=>Enabled("remote")&&storage.Current.Paired.Any(t=>t.Kid==key&&t.Internet&&t.Provisioned&&InternetProof.ValidKey(t.InternetKey));
    private void BroadcastOptions()
    {
        foreach(var w in peers.Values)if(Allowed(w))SendOptions(w);
    }
    private void SendOptions(Wire wire)
    {
        if(!wire.SupportsControls)return;
        var prefs=storage.Current;
        var d=prefs.Paired.FirstOrDefault(a=>a.Kid==wire.Kid);
        if(d==null||!Allowed(wire))return;
        var granted=d.Internet&&prefs.Internet;
        if(!CanShareMusic(wire,wire.AccessRevision))wire.Monitor.MusicRequest="";
        wire.Send(new {kind="controls",monitor=wire.SupportsMonitor?new{scope=wire.Monitor.Scope,design=DeskDesign.Safe(prefs.MonitorDesign),metrics=prefs.ShareMonitor,audio=d.Audio,
            music=CanShareMusic(wire,wire.AccessRevision),musicLocal=ScreenLocal(wire),
            screen=wire.SupportsScreen?(bool?)d.Screen:null,screenLocal=wire.SupportsScreen&&ScreenLocal(wire),
            screenshot=wire.SupportsScreenshot?(bool?)d.Screenshot:null}:null,terminal=d.Terminal&&wire.SupportsTerminal,desktopChat=d.DesktopChat,power=d.Power,registered=d.PowerKey!="",
            yogaBook=d.Power&&d.PowerKey!=""&&Yoga?.Bound!=null?(bool?)Usb:null,
            pending=Power.View(wire.SessionId),busy=engine.ActiveCount>0||engine.Delivering,remote=granted,access=AccessView(wire)});
        // Never provision or rotate a discovery key through a public route.
        if(wire.Via!="remote"&&wire.SupportsBoundInternet)wire.Send(new {kind="routeConfig",enabled=granted,
            internetKey=granted?d.InternetKey:"",receipt=granted&&!d.Provisioned,
            domain=granted?gateway?.Host??"":"",fixedHost=granted?prefs.FixedHost:"",
            locator=granted&&prefs.Locate&&prefs.FixedHost==""?d.Rendezvous:""});
    }
    private void PowerMessage(Wire wire,JsonElement p)
    {
        string rid=p.Str("rid",80),action=p.Str("action",20),op=p.Str("op",22);
        try{
            if(!HasPower(wire))throw new InvalidOperationException("Bật quyền Nguồn PC trong mục Thiết bị trên Windows.");
            if(op=="powerKey"){
                var spki=p.Str("publicKey",230);
                if(wire.Via=="remote"||!PowerProof.ValidKey(spki))throw new InvalidOperationException("Cần đăng ký khóa qua USB hoặc Wi-Fi.");
                lock(guard){
                    var old=storage.Current.Paired.FirstOrDefault(t=>t.Kid==wire.Kid);
                    if(old==null||!old.Power||!Allowed(wire))return;
                    if(old.PowerKey!=""&&old.PowerKey!=spki)throw new InvalidOperationException("Khóa xác nhận đã thay đổi. Tắt rồi bật lại quyền nguồn trên PC.");
                    if(old.PowerKey=="")storage.Change(s=>s with {Paired=s.Paired.Select(t=>t.Kid==wire.Kid?t with {PowerKey=spki}:t).ToArray()});
                }
                SendOptions(wire);Changed?.Invoke();return;
            }
            if(op=="powerCancel"){
                if(!Power.Cancel(wire.SessionId))throw new InvalidOperationException("Không có lệnh chờ của phiên này.");
                wire.Send(new {kind="powerAck",rid,cancelled=true});return;
            }
            var powerKey=storage.Current.Paired.FirstOrDefault(t=>t.Kid==wire.Kid)?.PowerKey??"";
            if(powerKey=="")throw new InvalidOperationException("Kết nối cục bộ để đăng ký xác thực nguồn trước.");
            if(action!="lock"&&(engine.ActiveCount!=0||engine.Delivering))throw new InvalidOperationException("Hãy đợi tác vụ Codex trong Umi Link kết thúc.");
            if(op=="powerPrepare"){
                var q=Power.Prepare(wire.SessionId,action,()=>Eligible(wire,action));
                wire.Send(new {kind="powerChallenge",rid,q.Action,q.Token,q.Expires});
                return;
            }
            if(op!="powerConfirm")throw new InvalidOperationException("Thao tác không hợp lệ.");
            string proof=p.Str("token",64);
            if(!PowerProof.Verify(powerKey,storage.Key,wire.Kid,action,proof,p.Str("signature",150)))
                throw new InvalidOperationException("Không xác minh được chữ ký của thiết bị.");
            Power.Confirm(wire.SessionId,wire.Name,action,proof,()=>Eligible(wire,action)&&
                storage.Current.Paired.Any(d=>d.Kid==wire.Kid&&d.PowerKey==powerKey));
            wire.Send(new {kind="powerAck",rid,action,cancelled=false});
        }catch(InvalidOperationException e){wire.Send(new {kind="powerError",rid,message=e.Message});}
    }
    private readonly object guard=new();
    private Pair? request;
    // Unknown handsets require a pairing window explicitly opened on this computer.
    private long window;
    private volatile Adapter[] adapters=[];
    private volatile string usbError="";
    private volatile string lanError="";
    public bool Online=>peers.Values.Any(Allowed);
    public Func<object?>? Quota;
    private PhoneCast? cast;
    public PhoneCast Cast=>cast??=new PhoneCast(Allowed);
    public void StartCast(JsonElement p)
    {
        if(!peers.TryGetValue(p.Str("kid",75),out var peer)||!Allowed(peer))
            throw new IOException("Chọn điện thoại Umi Link đang trực tuyến.");
        Cast.Request(peer,p);
    }
    private object DesktopPolicy()=>new {kind="desktopPolicy",view=false,input=false,shareQuota=storage.Current.ShareQuota};
    public event Action? Changed;
    public event Action<string>? Notify;
    public event Action? Pairing;
    public string Id => storage.Key[..24];
    public bool Lan => storage.Current.Lan && !storage.Current.Paused;
    public bool Usb => storage.Current.Usb && !storage.Current.Paused;
    public bool PairOpen=>Lan&&Json.Now<window&&request==null;
    public object Info()
    {
        var pair=request;
        return new {host=Id,lanError,usbError,until=window,
            addresses=adapters.Select(a=>new {ip=a.Ip.ToString(),name=a.Name}).ToArray(),
            request=pair==null?null:new {pair.Kid,pair.Ticket, pair.Name, pair.Code, pair.Via, pair.Expires,confirmed=pair.Tcs.Task.IsCompletedSuccessfully&&pair.Tcs.Task.Result},
            links=peers.Values.Where(x=>x.Open).Select(x=>x.View()).ToArray()};
    }
    public void Start()
    {
        if(storage.Current.Paired.Any(d=>d.Internet&&!InternetProof.ValidKey(d.InternetKey)))
            storage.Change(p=>p with{Paired=p.Paired.Select(d=>d.Internet&&!InternetProof.ValidKey(d.InternetKey)?
                d with{InternetKey=InternetProof.NewKey(),Provisioned=false}:d).ToArray()});
        gateway??=new RemoteGateway(storage,(client,token)=>Connect(client,"remote",token),()=>peers.Values.Any(w=>w.Via=="remote"&&Allowed(w)));
        gateway.Changed+=()=>{Changed?.Invoke();BroadcastOptions();};
        Power.Changed+=()=>{Changed?.Invoke();BroadcastOptions();};
        Power.Notice+=message=>Notify?.Invoke(message);
        gateway.Apply();
        // A single wait on the local USB listener must not occupy a worker
        // used for Codex events, Wi-Fi or the Internet gateway.
        _=Task.Factory.StartNew(UsbLoop,CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        _=Task.Run(LanLoop);
    }
    public void Permit(bool start)
    {
        lock(guard)
        {
            window=start?Json.Now+180000:0;
            if(!start){StopFindingLocked();request?.Deny();request=null;}
        }
        Changed?.Invoke();
    }
    public void Confirm(string ticket,bool accept)
    {
        lock(guard)
        {
            if(request is { } p && p.Ticket==ticket && Json.Now<p.Expires){
                if(accept)p.Tcs.TrySetResult(true);
                else{p.Deny();request=null;StopFindingLocked();window=0;}
            }
        }
        Changed?.Invoke();
    }
    public void Forget(string kid)
    {
        lock(guard)
        {
            storage.Change(s=>s with { Paired=s.Paired.Where(d=>d.Kid!=kid).ToArray() });
            engine.RevokeScheduled(kid);
            if(peers.TryRemove(kid,out var wire)) wire.Dispose();
            CancelDeviceAccessLocked(kid);
            if(request?.Kid==kid)request.Deny();
            window=0;
        }
        SettingsChanged();
    }
    public void SettingsChanged()
    {
        lock(guard)
        {
            if(storage.Current.Paused) window=0;
            if(!Lan)StopFindingLocked();
            if(!Usb||Yoga?.Bound==null)foreach(var w in peers.Values)w.YogaPending=null;
            if(request!=null && !Enabled(request.Via))request.Deny();
            foreach(var w in peers.Values) if(!Enabled(w.Via)) w.Dispose();
            if(accessAsk is {} a&&!Allowed(a.Wire))CancelDeviceAccessLocked(a.Wire.Kid);
            CheckScreenLocked();
        }
        engine.StopRestrictedBatches();
        gateway?.Apply();
        Power.Recheck();BroadcastOptions();
        Broadcast(DesktopPolicy());
        if(storage.Current.ShareQuota&&Quota?.Invoke() is object q)Broadcast(q);
        Changed?.Invoke();
    }
    public void Benchmark(string kid) { if(peers.TryGetValue(kid,out var w)) w.Benchmark(); }
    private void Quick(Wire wire,JsonElement p)
    {
        if(Allowed(wire)&&p.Str("op")=="castStatus")Cast.Status(wire,p);
    }
    private bool Enabled(string via) => via switch{"usb"=>Usb,"wifi"=>Lan,"remote"=>gateway?.Enabled==true&&storage.Current.Internet&&!storage.Current.Paused,_=>false};
    private bool Allowed(Wire w) => w.Open && Enabled(w.Via) && peers.TryGetValue(w.Kid,out var current) && current==w
        && storage.Current.Paired.Any(d=>d.Kid==w.Kid&&(w.Via!="remote"||d.Internet&&d.Provisioned));
    public void SendThreadJob(string kid,object payload)
    {
        if(peers.TryGetValue(kid,out var wire)&&Allowed(wire)&&
            CodexEngine.CanUseDesktop(storage.Current,kid,wire.Via=="remote"))wire.Send(payload);
    }
    public void Broadcast(object payload)
    {
        if(peers.IsEmpty) return;
        var data=Json.Bytes(payload);
        foreach (var w in peers.Values) if(Allowed(w)) w.Enqueue(data);
    }
    // ADB forwards to loopback even when the phone is using another route.
    // Do not repeatedly cancel outstanding AcceptEx requests during this idle
    // period. Wait for socket readiness on one background thread. Poll returns
    // immediately on arrival; its timeout only bounds the policy recheck.
    internal static void AcceptUsb(TcpListener listener,Func<bool> enabled,Action<TcpClient> dispatch,CancellationToken stop)
    {
        var server=listener.Server;
        server.Blocking=false;
        while(!stop.IsCancellationRequested&&enabled())
        {
            if(!server.Poll(750_000,SelectMode.SelectRead))continue;
            TcpClient client;
            try{client=listener.AcceptTcpClient();}
            catch(SocketException e) when(e.SocketErrorCode is SocketError.WouldBlock or SocketError.ConnectionAborted or SocketError.ConnectionReset){
                continue; // The phone may have disconnected between Poll and Accept.
            }
            try{
                if(stop.IsCancellationRequested||!enabled()){client.Dispose();return;}
                // NetworkStream requires a blocking socket. TLS and identity
                // checks are still performed in Connect, exactly as on Wi-Fi.
                client.Client.Blocking=true;
                dispatch(client);
            }catch{client.Dispose();throw;}
        }
    }
    private void UsbLoop()
    {
        var token=exit.Token;
        while(!token.IsCancellationRequested)
        {
            try{
                if(Usb){
                    using var listener=new TcpListener(IPAddress.Loopback,UsbPort);
                    listener.Start(12);
                    if(usbError!=""){usbError="";Changed?.Invoke();}
                    AcceptUsb(listener,()=>Usb,client=>{_=Task.Run(()=>Connect(client,"usb"));},token);
                }
            }
            catch(Exception ex) when(ex is SocketException or IOException or ObjectDisposedException or InvalidOperationException){
                if(token.IsCancellationRequested)return;
                if(usbError==""){usbError="Cổng USB chưa sẵn sàng. Đang thử lại.";Changed?.Invoke();}
            }
            if(token.WaitHandle.WaitOne(1000))return;
        }
    }
    public static Adapter[] Interfaces()
    {
        var rows=new List<Adapter>();
        foreach(var n in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up &&
            n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211))
        {
            var desc=(n.Name+" "+n.Description).ToLowerInvariant();
            if(new[]{"vpn","wintun","hyper-v","virtualbox","vmware","tailscale","zerotier","loopback","tap-windows","docker","vethernet"}.Any(desc.Contains)) continue;
            var props=n.GetIPProperties();
            if(!props.GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork)) continue;
            foreach(var unicast in props.UnicastAddresses.Where(a=>a.Address.AddressFamily==AddressFamily.InterNetwork))
            {
                var b=unicast.Address.GetAddressBytes();
                bool local=b[0]==10 || (b[0]==172 && b[1] is >=16 and <=31) || (b[0]==192 && b[1]==168);
                if(!local || unicast.PrefixLength is <8 or >30) continue;
                var bc=b.Zip(unicast.IPv4Mask.GetAddressBytes(),(v,m)=>(byte)(v | ~m)).ToArray();
                rows.Add(new Adapter(unicast.Address,unicast.IPv4Mask,new IPAddress(bc),n.Name));
            }
        }
        return rows.ToArray();
    }
    private async Task LanLoop()
    {
        var token=exit.Token;
        CancellationTokenSource? generation=null;
        string last="";
        Task[] workers=[];
        while(!token.IsCancellationRequested)
        {
            try
            {
                var current=Interfaces();
                string key=Lan+"|"+string.Join(",",current.Select(a=>a.Ip+"-"+a.Mask));
                if(key!=last||workers.Any(t=>t.IsCompleted))
                {
                    generation?.Cancel(); generation?.Dispose();
                    generation=CancellationTokenSource.CreateLinkedTokenSource(token);
                    adapters=current; last=key; lanError="";
                    workers=Lan?adapters.Select(a=>Announce(a,generation.Token)).ToArray():[];
                    Changed?.Invoke();
                }
            }
            catch { lanError="Chưa đọc được cấu hình mạng nội bộ."; }
            await Task.Delay(2400,token);
        }
    }
    // One receive per adapter remains outstanding across idle beacon periods.
    // The next beacon must never depend on cancelling a Windows socket read.
    internal static async Task DiscoveryLoop(UdpClient udp,Func<bool> enabled,Func<Task> send,
        Action<UdpReceiveResult> receive,TimeSpan period,CancellationToken stop)
    {
        Task<UdpReceiveResult>? incoming=null;
        try{
            while(!stop.IsCancellationRequested&&enabled()){
                await send();
                var next=Task.Delay(period,stop);
                while(!next.IsCompleted&&enabled()){
                    incoming??=udp.ReceiveAsync();
                    if(await Task.WhenAny(incoming,next)!=incoming)break;
                    var packet=await incoming;
                    incoming=null;
                    if(stop.IsCancellationRequested||!enabled())return;
                    receive(packet);
                }
            }
        }finally{
            if(incoming!=null){
                udp.Dispose();
                try{await incoming;}
                catch(Exception e)when(e is SocketException or ObjectDisposedException or OperationCanceledException){}
            }
        }
    }
    private async Task Announce(Adapter a,CancellationToken token)
    {
        var nonce=Json.Id();
        while (Lan && !token.IsCancellationRequested)
        {
            try
            {
                using var udp=new UdpClient(new IPEndPoint(a.Ip,0));
                udp.EnableBroadcast=true;
                var target=new IPEndPoint(a.Broadcast,BeaconPort);
                async Task SendBeacon()
                {
                    bool pairing=window>Json.Now;
                    string label=Convert.ToBase64String(Encoding.UTF8.GetBytes(pairing?storage.Current.Name:"PC · "+Id[..4]));
                    var beacon=Encoding.ASCII.GetBytes($"UML1|{Id}|{nonce}|{label}|{(pairing?1:0)}");
                    await udp.SendAsync(beacon,target,token);
                    await SendLookup(udp,target,token);
                }
                void HandleReply(UdpReceiveResult reply)
                {
                    var ip=reply.RemoteEndPoint.Address;
                    if(!InviteTarget.OnLan(ip,a)||reply.Buffer.Length>190)return;
                    var text=Encoding.ASCII.GetString(reply.Buffer);
                    if(text.StartsWith("UML2|OFFER|",StringComparison.Ordinal)){ReceiveLookup(text,ip,a);return;}
                    if(text==$"UML1|JOIN|{nonce}")_=Dial(a,ip,false);
                }
                await DiscoveryLoop(udp,()=>Lan,SendBeacon,HandleReply,TimeSpan.FromMilliseconds(1250),token);
            }
            catch(OperationCanceledException) when(token.IsCancellationRequested){return;}
            catch(Exception)
            {
                if(!token.IsCancellationRequested) {lanError="Không phát được tín hiệu trên "+a.Name; Changed?.Invoke();}
                await Task.Delay(3000,token);
            }
        }
    }
    public async Task Manual(string address)
    {
        if(!Lan || !IPAddress.TryParse(address,out var ip) || ip.ToString()!=address
            || !adapters.Any(a=>InviteTarget.OnLan(ip,a)))
            throw new InvalidOperationException("Nhập IPv4 của điện thoại trong cùng mạng LAN.");
        await Dial(adapters.First(a=>InviteTarget.OnLan(ip,a)),ip,true);
    }
    private async Task Dial(Adapter a,IPAddress ip,bool manual,InviteTarget? invitation=null,long generation=0)
    {
        if(!Lan || peers.Values.Any(w=>w.Open && w.Via=="wifi" && w.Address==ip.ToString()) || !dialing.TryAdd(ip.ToString(),0)) return;
        try
        {
            var client=new TcpClient(new IPEndPoint(a.Ip,0));
            try
            {
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(exit.Token);
                deadline.CancelAfter(2500);
                await client.ConnectAsync(ip,PhonePort,deadline.Token);
                _=Task.Run(()=>Connect(client,"wifi",default,invitation,generation));
                await Task.Delay(1800,exit.Token);
            }
            catch {client.Dispose();if(manual) throw new IOException(invitation==null?"Không thấy ứng dụng trên điện thoại. Mở mục Kết nối bằng IP trên máy đó.":"Không thấy điện thoại. Kiểm tra mạng và mở lại mã.");}
        }
        finally { dialing.TryRemove(ip.ToString(),out _); }
    }
    private async Task<bool> Approve(string kid,string name,string via,SslStream ssl,CancellationToken token,bool both,InviteTarget? invitation,long generation)
    {
        Pair pair;
        lock(guard)
        {
            if(invitation!=null&&(generation!=pairingGeneration||window<=Json.Now))return false;
            if(storage.Current.Paired.Any(d=>d.Kid==kid)){if(invitation!=null){StopFindingLocked();window=0;}return true;}
            if(!both||request!=null||!Enabled(via)||window<=Json.Now||storage.Current.Paired.Length>=20)return false;
            StopFindingLocked();
            pair=request=new Pair(Json.Id(),name,Json.CheckCode(storage.Key,kid),via,kid,Math.Min(window,Json.Now+90000),
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously));
        }
        try
        {
            await Wire.Write(ssl,Json.Bytes(new {kind="verify",name=storage.Current.Name,expires=pair.Expires,both=true}),token);
            Changed?.Invoke();Pairing?.Invoke();
            using var ackLimit=CancellationTokenSource.CreateLinkedTokenSource(token,pair.Cancel.Token);
            ackLimit.CancelAfter(TimeSpan.FromMilliseconds(Math.Max(1,pair.Expires-Json.Now)));
            var ack=Wire.Read(ssl,ackLimit.Token,512);
            try{
                // Read concurrently so closing the phone sheet invalidates the PC prompt.
                if(await Task.WhenAny(pair.Tcs.Task,ack)==ack&&!ValidAck(await ack,pair.Code))return false;
                if(!await pair.Tcs.Task.WaitAsync(ackLimit.Token))return false;
                await Wire.Write(ssl,Json.Bytes(new{kind="pcReady"}),ackLimit.Token);
                if(!ValidAck(await ack,pair.Code))return false;
            }finally{
                ackLimit.Cancel();
                try{await ack;}catch{}
            }
            lock(guard)
            {
                if(!Enabled(via)||request!=pair||pair.Expires<=Json.Now||window<=Json.Now||storage.Current.Paired.Length>=20)return false;
                storage.Change(s=>s with {Paired=s.Paired.Append(new Trust(kid,name,Json.Now)).ToArray()});
                window=0;
                return true;
            }
        }
        finally {lock(guard) {if(request==pair)request=null;pair.Cancel.Dispose();} Changed?.Invoke();}
    }
    private static bool ValidAck(JsonElement p,string code)=>p.Str("op")=="pairAck"&&p.Str("code")==code;
    internal async Task Connect(TcpClient client,string via,CancellationToken route=default,InviteTarget? invitation=null,long generation=0)
    {
        using var socket=client;
        bool remote=via=="remote";
        var limiter=remote?internetSlots:slots;
        if (!Enabled(via) || !limiter.Wait(0)) return;
        bool occupied=true;
        Wire? wire=null;
        try
        {
            client.NoDelay=true;
            client.Client.SetSocketOption(SocketOptionLevel.Socket,SocketOptionName.KeepAlive,true);
            using var ssl=new SslStream(client.GetStream(),false,(_,cert,_,_)=>
                cert is X509Certificate2 leaf&&leaf.NotBefore.ToUniversalTime()<=DateTime.UtcNow&&
                leaf.NotAfter.ToUniversalTime()>=DateTime.UtcNow&&(!remote||CanUseInternet(Json.Fingerprint(cert))));
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(exit.Token,route);
            deadline.CancelAfter(remote?12500:8000);
            await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions {
                ServerCertificate=storage.Cert,ClientCertificateRequired=true,
                EnabledSslProtocols=SslProtocols.Tls12 | SslProtocols.Tls13,
                CertificateRevocationCheckMode=X509RevocationMode.NoCheck, AllowRenegotiation=false
            },deadline.Token);
            if(!ssl.IsMutuallyAuthenticated || ssl.RemoteCertificate==null) return;
            var kid=Json.Fingerprint(ssl.RemoteCertificate);
            if(remote&&!CanUseInternet(kid))return;
            var intro=await Wire.Read(ssl,deadline.Token,2048);
            if(invitation!=null){
                if(via!="wifi"||!invitation.Matches(kid,intro.Str("invite",40),Json.Now))return;
            }else if(intro.Str("invite")!="")return;
            string name=Json.SafeName(intro.Str("name",80));
            if(name=="") name="Android";
            if(!remote&&intro.Str("op")=="probe")
            {
                await Wire.Write(ssl,Json.Bytes(new { kind="offer", name=storage.Current.Name, id=Id, pair=window>Json.Now, trusted=storage.Current.Paired.Any(d=>d.Kid==kid) }),deadline.Token);
                return;
            }
            bool presence=intro.Str("op")=="presence";
            if ((!presence&&intro.Str("op")!="connect") || intro.Str("host")!=Id || !Enabled(via)) return;
            if(presence&&(invitation!=null||!Guid.TryParseExact(intro.Str("rid",80),"D",out _)||
                !storage.Current.Paired.Any(phone=>phone.Kid==kid)))return;
            string authenticatedKey="";
            if(remote){
                var access=storage.Current.Paired.FirstOrDefault(d=>d.Kid==kid);
                if(access==null||!access.Internet||!access.Provisioned||!intro.Is("boundInternet"))return;
                authenticatedKey=access.InternetKey;
                if(!await InternetProof.Authenticate(ssl,authenticatedKey,storage.Key,kid,deadline.Token))return;
            }
            // A reachability check has no session, cannot request pairing or
            // displace the user's active wire. Recheck after the Internet proof.
            if(presence){
                var saved=storage.Current.Paired.FirstOrDefault(phone=>phone.Kid==kid);
                if(saved==null||!Enabled(via)||remote&&(!saved.Internet||!saved.Provisioned||saved.InternetKey!=authenticatedKey))return;
                await Wire.Write(ssl,Json.Bytes(new{kind="presence",id=Id,rid=intro.Str("rid")}),deadline.Token);
                return;
            }
            deadline.CancelAfter(96000);
            if(!remote&&!await Approve(kid,name,via,ssl,deadline.Token,intro.Is("pairAck"),invitation,generation))
            {
                await Wire.Write(ssl,Json.Bytes(new {kind="rejected",message=!intro.Is("pairAck")?"Cập nhật Umi Link trên điện thoại trước khi ghép mới.":storage.Current.Paired.Length>=20?"PC đã có 20 thiết bị. Hãy hủy ghép một máy cũ.":"Chưa được PC cho phép. Nhấn Ghép thiết bị trên PC rồi thử lại."}),deadline.Token);
                return;
            }
            lock(guard)
            {
                var trusted=storage.Current.Paired.FirstOrDefault(d=>d.Kid==kid);
                if(trusted==null||!Enabled(via)||remote&&(!trusted.Internet||!trusted.Provisioned||trusted.InternetKey!=authenticatedKey))return;
                wire=new Wire(client,ssl,kid,trusted.Name,via){SupportsControls=intro.Is("controls"),SupportsMonitor=intro.Is("monitor"),
                    SupportsScreen=intro.Is("controls")&&intro.Is("monitor")&&intro.Is("screen"),
                    SupportsScreenshot=intro.Is("monitor")&&intro.Is("screenshot"),SupportsTerminal=intro.Is("terminal"),SupportsBoundInternet=intro.Is("boundInternet")};
                if (peers.TryGetValue(kid,out var old)){CancelDeviceAccessLocked(kid);old.Dispose();}
                peers[kid]=wire;
            }
            occupied=false; limiter.Release();
            wire.Quick+=Quick;
            wire.Video+=Cast.Video;
            wire.Stats+=()=>Changed?.Invoke();
            wire.Send(new {kind="welcome",name=storage.Current.Name,id=Id,via});
            wire.Send(engine.State());
            wire.Send(DesktopPolicy());
            SendOptions(wire);
            if(storage.Current.ShareQuota&&Quota?.Invoke() is object stats)wire.Send(stats);
            Changed?.Invoke();Notify?.Invoke(wire.Name+" đã kết nối qua "+(via=="usb"?"USB":via=="remote"?"Internet":"Wi-Fi")+".");
            using var media=new MediaTransfer(engine.OpenMedia,()=>Allowed(wire),wire.Send,wire.Enqueue);
            await wire.Run(p=>
            {
                if(!Allowed(wire))return Task.CompletedTask;
                if(p.Str("op") is "monitorRead" or "audioSet"){MonitorMessage(wire,p);return Task.CompletedTask;}
                if(p.Str("op")=="monitorShot"){ScreenshotMessage(wire,p);return Task.CompletedTask;}
                if(p.Str("op") is "screenStart" or "screenPull" or "screenStop" or "screenInput"){ScreenMessage(wire,p);return Task.CompletedTask;}
                if(p.Str("op")=="accessChange"){AccessMessage(wire,p);return Task.CompletedTask;}
                if(p.Str("op") is "accessDecision" or "devicePolicy" or "setupInternet" or "monitorDesign")return Task.CompletedTask;
                if(p.Str("op")=="terminalRun"){Terminal.Request(wire,p,true);return Task.CompletedTask;}
                if(p.Str("op")=="terminalResult"){Terminal.Returned(wire,p);return Task.CompletedTask;}
                if(p.Str("op").StartsWith("terminal",StringComparison.Ordinal))return Task.CompletedTask;
                if(p.Str("op") is "mediaStart" or "mediaPull" or "mediaStop"){
                    media.Handle(p);return Task.CompletedTask;
                }
                if(p.Str("op")=="routeSaved"){
                    if(wire.Via=="remote"||!wire.SupportsBoundInternet)return Task.CompletedTask;
                    bool changed=false;
                    lock(guard){
                        var d=storage.Current.Paired.FirstOrDefault(x=>x.Kid==wire.Kid);
                        if(Allowed(wire)&&d is {Internet:true,Provisioned:false}&&storage.Current.Internet&&
                            InternetProof.Verify(d.InternetKey,storage.Key,wire.Kid,p.Str("nonce",50),p.Str("proof",50))){
                            storage.Change(q=>q with{Paired=q.Paired.Select(x=>x.Kid==wire.Kid?x with{Provisioned=true}:x).ToArray()});
                            changed=true;
                        }
                    }
                    if(changed){gateway?.Apply();Changed?.Invoke();}
                    return Task.CompletedTask;
                }
                if(p.Str("op")=="yogaStatus"||((p.Str("op") is "powerPrepare" or "powerConfirm")&&p.Str("action")==YogaBook.SleepAction))
                    return YogaMessage(wire,p);
                if(p.Str("op") is "powerPrepare" or "powerConfirm" or "powerCancel" or "powerKey"){
                    PowerMessage(wire,p);return Task.CompletedTask;
                }
                if(p.Str("op")=="sync")
                {
                    wire.Send(DesktopPolicy());
                    SendOptions(wire);
                    if(storage.Current.ShareQuota&&Quota?.Invoke() is object snapshot)wire.Send(snapshot);
                }
                return engine.Handle(p,wire.Send,()=>Allowed(wire),wire.Kid,wire.Via=="remote");
            });
        }
        catch(Exception ex) when(ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException or AuthenticationException or JsonException) {}
        catch(Exception ex) { if (!remote&&!exit.IsCancellationRequested) Notify?.Invoke("Kết nối "+via+" · "+Json.ShortError(ex)); }
        finally
        {
            if(occupied) limiter.Release();
            if(wire!=null)
            {
                wire.Dispose();Power.Cancel(wire.SessionId);Terminal.Cancel(wire);
                lock(guard){
                    if(accessAsk?.Wire==wire)CancelDeviceAccessLocked(wire.Kid);
                    if(screen?.Wire==wire)EndScreenLocked("Đã ngắt kết nối.");
                }
                Cast.Disconnected(wire);
                if (peers.TryRemove(new KeyValuePair<string,Wire>(wire.Kid,wire))) Changed?.Invoke();
            }
        }
    }
    public void Dispose()
    {
        exit.Cancel();CancelFind();Power.Dispose();terminal?.Dispose();gateway?.Dispose();
        Cast.Stop();
        lock(guard){request?.Deny();EndScreenLocked("PC đang thoát.");}
        foreach(var peer in peers.Values) peer.Dispose();
    }
}
