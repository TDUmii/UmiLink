using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using UmiLink;

namespace UmiLink.Tests;

public sealed partial class PairAndRemoteTests
{
    private static readonly IPAddress PhoneIp=IPAddress.Parse("192.168.50.27");
    private static readonly LinkServer.Adapter Local=new(IPAddress.Parse("192.168.50.20"),IPAddress.Parse("255.255.255.0"),IPAddress.Parse("192.168.50.255"),"LAN");
    private const long Time=1800000000000;
    [Fact] public void DiscoveryAndCertificateBindingAreDifferentChecks()
    {
        var key=new string('A',64);var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var binding=InviteTarget.Bind(key,token);
        var parsed=InviteTarget.ParseQr($"UMILINK2|{PhoneIp}|{binding}|{Time+90000}",[Local],Time);
        Assert.Equal(PhoneIp,parsed.Address);
        Assert.True(parsed.Matches(key,token,Time));
        Assert.False(parsed.Matches(key,"",Time));
        Assert.False(parsed.Matches(new string('B',64),token,Time));
        Assert.False(parsed.Matches(key,token,Time+90001));
        string nonce=Json.Id(),digits="021347";
        string reply=$"UML2|OFFER|{nonce}|{InviteTarget.Find(nonce,digits)}|{binding}";
        Assert.Equal(parsed,InviteTarget.ParseReply(reply,nonce,digits,PhoneIp,Local,Time+90000));
        Assert.Null(InviteTarget.ParseReply(reply,nonce,"123456",PhoneIp,Local,Time+90000));
        Assert.Null(InviteTarget.ParseReply(reply,Json.Id(),digits,PhoneIp,Local,Time+90000));
        Assert.Null(InviteTarget.ParseReply(reply,nonce,digits,Local.Ip,Local,Time+90000));
    }
    [Theory]
    [InlineData("127.0.0.1",100)]
    [InlineData("192.168.50.0",100)]
    [InlineData("192.168.50.255",100)]
    [InlineData("192.168.50.20",100)]
    [InlineData("192.168.51.24",100)]
    [InlineData("192.168.50.23:8080",100)]
    [InlineData("192.168.50.23",0)]
    [InlineData("192.168.50.23",150001)]
    [InlineData("example.org",120000)]
    [InlineData("::1",1000)]
    public void QrCannotSelectAnExternalHostPortOrExpiredInvite(string ip,long offset)
    {
        string payload=$"UMILINK2|{ip}|{new string('A',64)}|{Time+offset}";
        Assert.Throws<InvalidOperationException>(()=>InviteTarget.ParseQr(payload,[Local],Time));
    }
    private sealed class Route : IRemoteGateway
    {
        public bool Enabled=>true;
        public string Host=>"example.org";
        public event Action? Changed;
        public void Apply(bool restart=false)=>Changed?.Invoke();
        public object View()=>new {phase="ready"};
        public void Dispose(){}
    }
    private sealed class Connection : IDisposable
    {
        private readonly CancellationTokenSource limit=new(11000);
        private readonly TcpClient socket=new();
        public SslStream Tls=null!;
        public Task Handler=null!;
        public async Task Open(LinkServer server,Storage phone,Storage pc,string via="usb")
        {
            var ct=limit.Token;
            using var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start(1);
            await socket.ConnectAsync((IPEndPoint)listener.LocalEndpoint,ct);
            Handler=server.Connect(await listener.AcceptTcpClientAsync(ct),via,ct);
            listener.Stop();
            Tls=new SslStream(socket.GetStream(),false,(_,cert,_,_)=>cert!=null&&Json.Fingerprint(cert)==pc.Key);
            await Tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions{
                TargetHost="umi.test",ClientCertificates=new X509CertificateCollection{phone.Cert},
                EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13,CertificateRevocationCheckMode=X509RevocationMode.NoCheck},ct);
        }
        public async Task Send(object data)=>await Wire.Write(Tls,Json.Bytes(data),limit.Token);
        public async Task<JsonElement> Next(string kind="")
        {
            while(true){
                var p=await Wire.Read(Tls,limit.Token);
                if(p.Str("kind")=="ping"){await Send(new{op="pong",id=p.Num("id")});continue;}
                if(kind==""||p.Str("kind")==kind)return p;
            }
        }
        public void Dispose(){limit.Cancel();Tls?.Dispose();socket.Dispose();limit.Dispose();}
    }
    [Theory]
    [InlineData("pc-first")]
    [InlineData("phone-first")]
    [InlineData("pc-deny")]
    [InlineData("pc-cancel-after-yes")]
    [InlineData("wrong-code")]
    [InlineData("phone-cancel")]
    [InlineData("no-window")]
    [InlineData("old-client")]
    [InlineData("pause")]
    public async Task ANewPairNeedsAnOpenWindowAndBothLocalApprovals(string mode)
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        using var engine=new CodexEngine(pc);
        using var server=new LinkServer(pc,engine);
        using var wire=new Connection();
        Assert.False(server.PairOpen);
        if(mode!="no-window")server.Permit(true);
        await wire.Open(server,phone,pc);
        await wire.Send(new{op="connect",host=server.Id,name="Test",pairAck=mode!="old-client"});
        var first=await wire.Next();
        if(mode is "no-window" or "old-client"){
            Assert.Equal("rejected",first.Str("kind"));Assert.Empty(pc.Current.Paired);return;
        }
        Assert.Equal("verify",first.Str("kind"));Assert.True(first.Is("both"));
        var prompt=JsonSerializer.SerializeToElement(server.Info(),Json.Options).Get("request");
        var ticket=prompt.Str("ticket");string expected=Json.CheckCode(pc.Key,phone.Key);
        Assert.Equal(expected,prompt.Str("code"));Assert.Empty(pc.Current.Paired);
        Assert.Equal("",first.Str("code")); // handset derives the code independently
        if(mode=="phone-first")await wire.Send(new{op="pairAck",code=expected});
        if(mode=="phone-cancel"){wire.Tls.Dispose();}
        else if(mode=="pause"){
            pc.Change(s=>s with{Paused=true});server.SettingsChanged();
        }
        else{
            server.Confirm(ticket,mode!="pc-deny");
            if(mode=="pc-cancel-after-yes"){
                Assert.Equal("pcReady",(await wire.Next()).Str("kind"));
                server.Confirm(ticket,false);
            }else if(mode is "pc-first" or "wrong-code"){
                Assert.Equal("pcReady",(await wire.Next()).Str("kind"));
                Assert.Empty(pc.Current.Paired);Assert.False(server.Online);
                await wire.Send(new{op="pairAck",code=mode=="wrong-code"?"invalid":expected});
            }
        }
        if(mode is "phone-first" or "pc-first"){
            Assert.Equal("usb",(await wire.Next("welcome")).Str("via"));
            var entry=Assert.Single(pc.Current.Paired);
            Assert.Equal(phone.Key,entry.Kid);Assert.False(entry.Power);Assert.False(entry.Internet);Assert.False(server.PairOpen);
        }else{
            await wire.Handler.WaitAsync(TimeSpan.FromSeconds(4));
            Assert.Empty(pc.Current.Paired);Assert.False(server.Online);
        }
    }
    private static string Proof(string key,string pc,string phone,string nonce)=>Convert.ToBase64String(
        HMACSHA256.HashData(Convert.FromBase64String(key),InternetProof.Input(pc,phone,nonce)));
    [Theory]
    [InlineData("wifi")]
    [InlineData("usb")]
    [InlineData("remote")]
    public async Task PresenceDoesNotReplaceTheActiveSessionOrDiscloseItsContent(string via)
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        var key=InternetProof.NewKey();
        pc.Change(s=>s with{Lan=true,Usb=true,Internet=true,Paired=[new Trust(phone.Key,"Test",Json.Now,Internet:true,InternetKey:key,Provisioned:true)]});
        using var engine=new CodexEngine(pc);
        using var server=new LinkServer(pc,engine,transport:new Route());
        using var active=new Connection();await active.Open(server,phone,pc,"usb");
        await active.Send(new{op="connect",host=server.Id,controls=true,pairAck=true});
        await active.Next("controls");Assert.True(server.Online);
        string rid=Guid.NewGuid().ToString("D");
        using var other=new Connection();await other.Open(server,phone,pc,via);
        await other.Send(new{op="presence",host=server.Id,rid,boundInternet=true});
        if(via=="remote"){
            var challenge=await other.Next();Assert.Equal("remoteProof",challenge.Str("kind"));
            await other.Send(new{op="remoteProof",proof=Proof(key,pc.Key,phone.Key,challenge.Str("nonce"))});
        }
        var response=await other.Next();
        Assert.Equal("presence",response.Str("kind"));Assert.Equal(server.Id,response.Str("id"));Assert.Equal(rid,response.Str("rid"));
        Assert.Equal(3,response.EnumerateObject().Count());
        await other.Handler.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.False(active.Handler.IsCompleted);Assert.True(server.Online);Assert.False(server.PairOpen);
        await active.Send(new{op="sync"});Assert.Equal("controls",(await active.Next("controls")).Str("kind"));
    }
    [Theory]
    [InlineData("unknown")]
    [InlineData("invalid-id")]
    [InlineData("other-pc")]
    [InlineData("wrong-key")]
    [InlineData("revoked")]
    [InlineData("missing-proof")]
    public async Task PresenceRejectsUnpairedOrUnprovenChecksWithoutPairingOrOpeningAChat(string mode)
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        var key=InternetProof.NewKey();
        bool remote=mode is "wrong-key" or "revoked" or "missing-proof";
        pc.Change(s=>s with{Lan=true,Internet=true,Paired=mode=="unknown"?[]:[new Trust(phone.Key,"Test",Json.Now,Internet:true,InternetKey:key,Provisioned:true)]});
        using var engine=new CodexEngine(pc);using var server=new LinkServer(pc,engine,transport:new Route());
        int prompts=0;server.Pairing+=()=>prompts++;
        server.Permit(true);
        using var peer=new Connection();await peer.Open(server,phone,pc,remote?"remote":"wifi");
        await peer.Send(new{op="presence",host=mode=="other-pc"?"Different":server.Id,rid=mode=="invalid-id"?"xxx":Guid.NewGuid().ToString("D"),
            boundInternet=mode!="missing-proof",pairAck=true});
        if(remote&&mode!="missing-proof"){
            var challenge=await peer.Next();Assert.Equal("remoteProof",challenge.Str("kind"));
            if(mode=="revoked")server.DevicePolicy(phone.Key,"internet",false);
            await peer.Send(new{op="remoteProof",proof=Proof(mode=="wrong-key"?InternetProof.NewKey():key,pc.Key,phone.Key,challenge.Str("nonce"))});
        }
        await peer.Handler.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.False(server.Online);Assert.Equal(0,prompts);
        Assert.Equal(mode=="unknown"?0:1,pc.Current.Paired.Length);
        await Assert.ThrowsAnyAsync<IOException>(()=>peer.Next());
    }
    [Theory]
    [InlineData("valid")]
    [InlineData("other-key")]
    [InlineData("other-device")]
    [InlineData("wrong-nonce")]
    [InlineData("disabled-before-reply")]
    [InlineData("missing-feature")]
    [InlineData("oversize")]
    public async Task InternetRequiresCurrentProofBeforeSendingAnyApplicationData(string mode)
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        var key=InternetProof.NewKey();
        pc.Change(s=>s with{Internet=true,Paired=[new Trust(phone.Key,"Test",Json.Now,Internet:true,InternetKey:key,Provisioned:true)]});
        using var engine=new CodexEngine(pc);
        using var server=new LinkServer(pc,engine,transport:new Route());
        using var wire=new Connection();await wire.Open(server,phone,pc,"remote");
        await wire.Send(new{op="connect",host=server.Id,controls=true,boundInternet=mode!="missing-feature"});
        if(mode!="missing-feature"){
            var first=await wire.Next();
            Assert.Equal("remoteProof",first.Str("kind"));
            Assert.False(server.Online);
            var nonce=first.Str("nonce");Assert.True(InternetProof.ValidKey(nonce));
            if(mode=="disabled-before-reply")server.DevicePolicy(phone.Key,"internet",false);
            string proof=Proof(mode=="other-key"?InternetProof.NewKey():key,pc.Key,mode=="other-device"?pc.Key:phone.Key,
                mode=="wrong-nonce"?InternetProof.NewKey():nonce);
            await wire.Send(new{op="remoteProof",proof,padding=mode=="oversize"?new string('x',600):""});
        }
        if(mode=="valid"){
            var hello=await wire.Next();
            Assert.Equal("welcome",hello.Str("kind"));Assert.Equal("remote",hello.Str("via"));Assert.True(server.Online);
            await wire.Next("controls");
            // A remote client never receives keys or a fresh route configuration on sync.
            await wire.Send(new{op="sync"});
            for(int i=0;i<8;i++){
                var p=await wire.Next();Assert.NotEqual("routeConfig",p.Str("kind"));
                Assert.DoesNotContain(key,p.GetRawText());if(p.Str("kind")=="controls")break;
            }
            server.DevicePolicy(phone.Key,"internet",false);
            var current=Assert.Single(pc.Current.Paired);
            Assert.Equal("",current.InternetKey);Assert.False(current.Provisioned);
            server.DevicePolicy(phone.Key,"internet",true);
            Assert.NotEqual(key,pc.Current.Paired[0].InternetKey);Assert.False(pc.Current.Paired[0].Provisioned);
        }
        await wire.Handler.WaitAsync(TimeSpan.FromSeconds(4));
        Assert.False(server.Online);
    }
    [Fact] public async Task ALocalReceiptIsRequiredBeforeOpeningATunnel()
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        pc.Change(s=>s with{Internet=true,Paired=[new Trust(phone.Key,"Test",Json.Now)]});
        using var engine=new CodexEngine(pc);using var server=new LinkServer(pc,engine,transport:new Route());
        server.DevicePolicy(phone.Key,"internet",true);
        Assert.False(RemoteGateway.ShouldRun(pc.Current));
        using var wire=new Connection();await wire.Open(server,phone,pc);
        await wire.Send(new{op="connect",host=server.Id,controls=true,boundInternet=true});
        var settings=await wire.Next("routeConfig");
        Assert.True(settings.Is("receipt"));
        var key=settings.Str("internetKey");Assert.True(InternetProof.ValidKey(key));
        var nonce=InternetProof.NewKey();
        await wire.Send(new{op="routeSaved",nonce,proof=InternetProof.NewKey()});
        await wire.Send(new{op="sync"});
        Assert.True((await wire.Next("routeConfig")).Is("receipt"));
        Assert.False(RemoteGateway.ShouldRun(pc.Current));
        await wire.Send(new{op="routeSaved",nonce,proof=Proof(key,pc.Key,phone.Key,nonce)});
        await wire.Send(new{op="sync"});
        Assert.False((await wire.Next("routeConfig")).Is("receipt"));
        Assert.True(RemoteGateway.ShouldRun(pc.Current));
        Assert.DoesNotContain(key,JsonSerializer.Serialize(server.Info()));
        server.Forget(phone.Key);
        Assert.False(RemoteGateway.ShouldRun(pc.Current));Assert.False(server.Online);
    }

    [Fact] public async Task FirstTimeSetupIsLocalTargetedAndWaitsForTheReceipt()
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        var first=new Trust(phone.Key,"New",1);
        var other=DeviceAccess.Set(new Trust("other","Other",1),"internet",true);
        pc.Change(s=>s with{Paired=[first,other],Locate=false,FixedHost="desk.example.com"});
        using var engine=new CodexEngine(pc);using var server=new LinkServer(pc,engine,transport:new Route());
        Assert.Throws<InvalidOperationException>(()=>server.SetupInternet(phone.Key,["other"]));
        using var wire=new Connection();await wire.Open(server,phone,pc);
        await wire.Send(new{op="connect",host=server.Id,controls=true,boundInternet=true});
        Assert.False((await wire.Next("routeConfig")).Is("enabled"));
        await wire.Send(new{op="setupInternet",kid=phone.Key,alsoOnline=new[]{"other"}});
        await wire.Send(new{op="sync"});
        Assert.False((await wire.Next("routeConfig")).Is("enabled"));
        Assert.Throws<InvalidOperationException>(()=>server.SetupInternet("other",[]));
        Assert.Throws<InvalidOperationException>(()=>server.SetupInternet(phone.Key,[]));
        Assert.False(pc.Current.Internet);
        server.SetupInternet(phone.Key,["other"]);
        Assert.Equal(other,pc.Current.Paired[1]);
        Assert.False(pc.Current.Locate);Assert.Equal("desk.example.com",pc.Current.FixedHost);
        var cfg=await wire.Next("routeConfig");
        Assert.True(cfg.Is("enabled"));Assert.True(cfg.Is("receipt"));Assert.False(RemoteGateway.ShouldRun(pc.Current));
        Assert.False(pc.Current.Paired[0].Audio);Assert.False(pc.Current.Paired[0].DesktopChat);
        var nonce=InternetProof.NewKey();
        await wire.Send(new{op="routeSaved",nonce,proof=Proof(cfg.Str("internetKey"),pc.Key,phone.Key,nonce)});
        await wire.Send(new{op="sync"});
        Assert.False((await wire.Next("routeConfig")).Is("receipt"));
        Assert.True(RemoteGateway.ShouldRun(pc.Current));
        Assert.DoesNotContain(cfg.Str("internetKey"),JsonSerializer.Serialize(server.Info()));
    }

    private sealed class DeskAudio:IWindowsAudio
    {
        internal AudioSnapshot Current=new(new("internal-speaker-id",false,60),new("internal-capture-id",true,0));
        internal int Count;
        public AudioSnapshot Read()=>Current;
        public bool Apply(AudioChange c,AudioSnapshot previous,Func<Func<bool>,bool> authorized)
        {
            if(previous!=Current)return false;
            return authorized(()=>{
                Count++;
                Current=c.Target switch{
                    "mic"=>Current with{Mic=Current.Mic! with{Muted=c.Value==1}},
                    "speaker"=>Current with{Speaker=Current.Speaker! with{Muted=c.Value==1}},
                    _=>Current with{Speaker=Current.Speaker! with{Volume=c.Value}}};
                return true;
            });
        }
    }
    [Theory]
    [InlineData("usb")]
    [InlineData("remote")]
    public async Task MetricsAndAudioAreIsolatedFromOtherPrivilegesAndVerifyEndpointChanges(string via)
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        var key=InternetProof.NewKey();var audio=new DeskAudio();
        pc.Change(s=>s with{Internet=true,Paired=[new Trust(phone.Key,"Phone",1,Internet:true,InternetKey:key,Provisioned:true,DesktopChat:true,Terminal:true,Power:true)]});
        using var engine=new CodexEngine(pc);using var server=new LinkServer(pc,engine,transport:new Route()){Audio=audio};
        using var wire=new Connection();await wire.Open(server,phone,pc,via);
        await wire.Send(new{op="connect",host=server.Id,controls=true,boundInternet=true,monitor=true});
        if(via=="remote"){
            var challenge=await wire.Next("remoteProof");
            await wire.Send(new{op="remoteProof",proof=Proof(key,pc.Key,phone.Key,challenge.Str("nonce"))});
        }
        var options=(await wire.Next("controls")).Get("monitor");
        var scope=options.Str("scope");
        Assert.Equal(24,scope.Length);Assert.False(options.Is("audio"));Assert.True(options.Is("metrics"));
        await wire.Send(new{op="monitorRead",scope,rid=Guid.NewGuid()});
        var sample=await wire.Next("monitorSample");
        Assert.Equal(JsonValueKind.Null,sample.Get("audio").ValueKind);
        Assert.True(sample.Get("vitals").Num("memory")>0);
        Assert.DoesNotContain("generation",sample.GetRawText());
        await wire.Send(new{op="audioSet",scope,rid=Guid.NewGuid(),target="mic",value=false,ticket=Json.Id()});
        Assert.Contains("quyền",(await wire.Next("monitorError")).Str("message"));
        Assert.Equal(0,audio.Count);
        server.DevicePolicy(phone.Key,"audio",true);
        Assert.True((await wire.Next("controls")).Get("monitor").Is("audio"));
        pc.Change(s=>s with{ShareMonitor=false});server.SettingsChanged();
        Assert.False((await wire.Next("controls")).Get("monitor").Is("metrics"));
        await Task.Delay(700);
        await wire.Send(new{op="monitorRead",scope,rid=Guid.NewGuid()});
        var fresh=await wire.Next("monitorSample");
        Assert.Equal(JsonValueKind.Null,fresh.Get("vitals").ValueKind);
        Assert.DoesNotContain("internal-",fresh.GetRawText());
        var token=fresh.Get("audio").Str("ticket");
        var rid=Guid.NewGuid();
        await wire.Send(new{op="audioSet",scope,rid,target="volume",value=26,ticket=token});
        var ack=await wire.Next("monitorSample");
        Assert.Equal(rid.ToString(),ack.Str("rid"));
        Assert.Equal(26,ack.Get("audio").Num("volume"));Assert.Equal(1,audio.Count);
        Assert.True(ack.Get("audio").Is("mic"));
        await Task.Delay(180);
        await wire.Send(new{op="audioSet",scope,rid=Guid.NewGuid(),target="mic",value=false,ticket=token});
        await wire.Next("monitorError");Assert.Equal(1,audio.Count);
        audio.Current=audio.Current with{Mic=new("changed",true,0)};
        await Task.Delay(180);
        await wire.Send(new{op="audioSet",scope,rid=Guid.NewGuid(),target="mic",value=false,ticket=ack.Get("audio").Str("ticket")});
        await wire.Next("monitorError");Assert.True(audio.Current.Mic!.Muted);Assert.Equal(1,audio.Count);
        server.DevicePolicy(phone.Key,"audio",false);
        Assert.False((await wire.Next("controls")).Get("monitor").Is("audio"));
        Assert.True(pc.Current.Paired[0].DesktopChat);Assert.True(pc.Current.Paired[0].Internet);
    }
    [Theory]
    [InlineData("usb")]
    [InlineData("remote")]
    public async Task AMonitorShotIsSavedOnlyOnceByItsOwnPeerAndReturnsNoImageOrFilesystemPath(string via)
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        var key=InternetProof.NewKey();
        pc.Change(s=>s with{ShareMonitor=false,Internet=true,Paired=[new Trust(phone.Key,"Phone",1,Internet:true,InternetKey:key,Provisioned:true)]});
        int captures=0;
        using var engine=new CodexEngine(pc);
        using var server=new LinkServer(pc,engine,transport:new Route()){
            SaveScreenshot=allowed=>allowed(()=>Interlocked.Increment(ref captures))
        };
        using var wire=new Connection();await wire.Open(server,phone,pc,via);
        await wire.Send(new{op="connect",host=server.Id,controls=true,boundInternet=true,monitor=true,screenshot=true});
        if(via=="remote"){
            var challenge=await wire.Next("remoteProof");
            await wire.Send(new{op="remoteProof",proof=Proof(key,pc.Key,phone.Key,challenge.Str("nonce"))});
        }
        var initial=(await wire.Next("controls")).Get("monitor");
        var scope=initial.Str("scope");
        Assert.Equal(JsonValueKind.False,initial.Get("screenshot").ValueKind);
        async Task<JsonElement> Snap(string ticket){
            var rid=Guid.NewGuid();
            await wire.Send(new{op="monitorShot",scope,rid,ticket});
            var result=await wire.Next("monitorShotResult");
            Assert.Equal(rid.ToString(),result.Str("rid"));Assert.Equal(scope,result.Str("scope"));
            Assert.Equal(new[]{"kind","message","ok","rid","scope"},result.EnumerateObject().Select(e=>e.Name).Order().ToArray());
            return result;
        }
        Assert.False((await Snap(Json.Id())).Is("ok"));
        Assert.Equal(0,captures);
        server.DevicePolicy(phone.Key,"screenshot",true);
        Assert.True((await wire.Next("controls")).Get("monitor").Is("screenshot"));
        await wire.Send(new{op="monitorRead",scope,rid=Guid.NewGuid()});
        var sample=await wire.Next("monitorSample");
        Assert.Equal(JsonValueKind.Null,sample.Get("vitals").ValueKind);
        Assert.Equal(JsonValueKind.Null,sample.Get("audio").ValueKind);
        var token=sample.Str("shotTicket");
        Assert.Equal(24,token.Length);
        Assert.True((await Snap(token)).Is("ok"));
        Assert.False((await Snap(token)).Is("ok"));
        Assert.Equal(1,captures);
        await Task.Delay(720);
        await wire.Send(new{op="monitorRead",scope,rid=Guid.NewGuid()});
        var next=(await wire.Next("monitorSample")).Str("shotTicket");
        Assert.NotEqual(token,next);
        server.DevicePolicy(phone.Key,"screenshot",false);
        Assert.False((await wire.Next("controls")).Get("monitor").Is("screenshot"));
        Assert.False((await Snap(next)).Is("ok"));
        Assert.Equal(1,captures);
    }
}
