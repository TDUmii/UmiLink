using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using UmiLink;

namespace UmiLink.Tests;

public sealed class RemotePowerTests
{
    private static JsonElement El(object? value)=>JsonSerializer.SerializeToElement(value,Json.Options);
    private static readonly Func<bool> Allowed=()=>true;
    private const string Owner="confirmed-device-session";

    // Deterministic local time. No unit test invokes Windows power APIs.
    private sealed class Clock : TimeProvider
    {
        private long ms=1_800_000_000_000;
        private readonly List<Timer> entries=[];
        public override DateTimeOffset GetUtcNow()=>DateTimeOffset.FromUnixTimeMilliseconds(ms);
        public override ITimer CreateTimer(TimerCallback callback,object? state,TimeSpan due,TimeSpan period)
        {
            var timer=new Timer(this,callback,state);
            timer.Change(due,period);
            entries.Add(timer);return timer;
        }
        public void Tick(long amount)
        {
            ms+=amount;
            foreach(var timer in entries.ToArray())timer.Invoke(ms);
        }
        private sealed class Timer(Clock owner,TimerCallback callback,object? state): ITimer
        {
            long when=long.MaxValue;
            public bool Change(TimeSpan dueTime,TimeSpan period)
            {
                when=dueTime<TimeSpan.Zero?long.MaxValue:owner.ms+(long)dueTime.TotalMilliseconds;
                return true;
            }
            public void Invoke(long at){if(at>=when){Dispose();callback(state);}}
            public void Dispose(){when=long.MaxValue;}
            public ValueTask DisposeAsync(){Dispose();return ValueTask.CompletedTask;}
        }
    }
    [Theory]
    [InlineData("lock",5)]
    [InlineData("sleep",15)]
    [InlineData("restart",30)]
    [InlineData("shutdown",30)]
    public async Task OnlyThePreparedActionCanExecuteOnce(string action,int seconds)
    {
        var time=new Clock();
        var recorded=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls=0;
        using var pc=new PowerControl(a=>{Interlocked.Increment(ref calls);recorded.TrySetResult(a);return Task.CompletedTask;},time);
        var ticket=pc.Prepare(Owner,action,Allowed);
        Assert.Equal(24,ticket.Token.Length);
        Assert.Equal(60000,ticket.Expires-time.GetUtcNow().ToUnixTimeMilliseconds());
        Assert.Throws<InvalidOperationException>(()=>pc.Confirm("other","R",action,ticket.Token,Allowed));
        pc.Confirm(Owner,"Android",action,ticket.Token,Allowed);
        Assert.False(pc.Cancel("other"));
        Assert.True(pc.Waiting);
        Assert.False(El(pc.View("other")).Is("mine"));
        Assert.True(El(pc.View(Owner)).Is("mine"));
        Assert.Equal(seconds*1000,El(pc.View()).Num("remain"));
        Assert.Throws<InvalidOperationException>(()=>pc.Prepare(Owner,action,Allowed));
        time.Tick(seconds*1000-1);
        Assert.False(recorded.Task.IsCompleted);
        time.Tick(1);
        Assert.Equal(action,await recorded.Task.WaitAsync(TimeSpan.FromSeconds(2)));
        time.Tick(300000);
        Assert.False(pc.Waiting);Assert.Equal(1,calls);
        Assert.Throws<InvalidOperationException>(()=>pc.Confirm(Owner,"R",action,ticket.Token,Allowed));
    }
    [Fact]
    public void DenyUnknownRevokedExpiredAndReplayedRequests()
    {
        var time=new Clock();
        using var pc=new PowerControl(_=>throw new Exception("not invoked"),time);
        foreach(var input in new[]{"", "Lock","suspend","shutdown /f", "shutdown\n", "reboot", "lock /t 0"})
            Assert.Throws<InvalidOperationException>(()=>pc.Prepare(Owner,input,Allowed));
        Assert.Throws<InvalidOperationException>(()=>pc.Prepare(Owner,"lock",()=>false));
        var proof=pc.Prepare(Owner,"lock",Allowed);
        Assert.Throws<InvalidOperationException>(()=>pc.Confirm(Owner,"R","restart",proof.Token,Allowed));
        Assert.Throws<InvalidOperationException>(()=>pc.Confirm(Owner,"R","lock",proof.Token,Allowed));
        var stale=pc.Prepare(Owner,"shutdown",Allowed);
        time.Tick(60000);
        Assert.Throws<InvalidOperationException>(()=>pc.Confirm(Owner,"R","shutdown",stale.Token,Allowed));
        var c=pc.Prepare(Owner,"sleep",Allowed);
        pc.Cancel(Owner);
        Assert.Throws<InvalidOperationException>(()=>pc.Confirm(Owner,"R","sleep",c.Token,Allowed));
        Assert.False(pc.Waiting);
    }
    [Theory]
    [InlineData("pc")]
    [InlineData("phone")]
    [InlineData("permission")]
    [InlineData("exit")]
    [InlineData("suspended")]
    [InlineData("busy")]
    public async Task DoNotRunAfterCancellationOrStaleCountdown(string how)
    {
        bool allowed=true;
        var time=new Clock();int calls=0;
        using var pc=new PowerControl(_=>{Interlocked.Increment(ref calls);return Task.CompletedTask;},time);
        var proof=pc.Prepare(Owner,"shutdown",Allowed);
        pc.Confirm(Owner,"R","shutdown",proof.Token,()=>allowed);
        var finished=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        pc.Changed+=()=>{if(!pc.Waiting)finished.TrySetResult();};
        switch(how){
            case "pc":Assert.True(pc.Cancel());break;
            case "phone":Assert.True(pc.Cancel(Owner));break;
            case "permission":allowed=false;pc.Recheck();break;
            case "busy":allowed=false;break;
            case "exit":pc.Dispose();break;
        }
        time.Tick(how=="suspended"?120000:30000);
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Null(pc.View());Assert.Equal(0,calls);
    }
    [Theory]
    [InlineData("phone")]
    [InlineData("disconnect")]
    [InlineData("revoke")]
    [InlineData("executeMock")]
    public async Task PairedTlsSessionEnrollsChallengesAndHonorsRevocation(string outcome)
    {
        using var pcFolder=new Scratch();
        using var phoneFolder=new Scratch();
        using var pc=new Storage(pcFolder.Path);
        using var phone=new Storage(phoneFolder.Path);
        pc.Change(p=>p with{Paired=[new Trust(phone.Key,"Android",Json.Now)]});
        using var engine=new CodexEngine(pc);
        var clock=new Clock();
        var result=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var host=new LinkServer(pc,engine,new PowerControl(a=>{result.TrySetResult(a);return Task.CompletedTask;},clock));
        using var deadline=new CancellationTokenSource(9000);
        var ct=deadline.Token;
        using var listen=new TcpListener(IPAddress.Loopback,0);
        listen.Start(1);
        using var tcp=new TcpClient();
        await tcp.ConnectAsync((IPEndPoint)listen.LocalEndpoint,ct);
        var handler=host.Connect(await listen.AcceptTcpClientAsync(ct),"usb",ct);
        listen.Stop();
        using var tls=new SslStream(tcp.GetStream(),false,(_,cert,_,_)=>cert!=null&&Json.Fingerprint(cert)==pc.Key);
        await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions{
            TargetHost="umi.test",ClientCertificates=new X509CertificateCollection{phone.Cert},
            EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13,CertificateRevocationCheckMode=X509RevocationMode.NoCheck},ct);
        async Task Send(object message)=>await Wire.Write(tls,Json.Bytes(message),ct);
        async Task<JsonElement> Receive(string kind,Func<JsonElement,bool>? match=null){
            while(true){
                var p=await Wire.Read(tls,ct);
                if(p.Str("kind")=="ping")await Send(new{op="pong",id=p.Num("id")});
                if(p.Str("kind")==kind&&(match==null||match(p)))return p;
            }
        }
        await Send(new {op="connect",host=host.Id,controls=true,name="test"});
        Assert.Equal("usb",(await Receive("welcome")).Str("via"));
        Assert.False((await Receive("controls")).Is("power"));
        await Send(new{op="powerPrepare",rid="denied",action="shutdown"});
        Assert.Equal("denied",(await Receive("powerError")).Str("rid"));
        host.DevicePolicy(phone.Key,"power",true);
        Assert.False((await Receive("controls",p=>p.Is("power"))).Is("registered"));
        using var signer=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var key=Convert.ToBase64String(signer.ExportSubjectPublicKeyInfo());
        await Send(new {op="powerKey",rid="register",publicKey=key});
        await Receive("controls",p=>p.Is("registered"));
        using var other=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        await Send(new {op="powerKey",rid="replace",publicKey=Convert.ToBase64String(other.ExportSubjectPublicKeyInfo())});
        Assert.Equal("replace",(await Receive("powerError")).Str("rid"));
        Assert.Equal(key,pc.Current.Paired.Single().PowerKey);
        const string action="shutdown";
        await Send(new {op="powerPrepare",action,rid="ask"});
        var challenge=await Receive("powerChallenge");
        string token=challenge.Str("token");
        Assert.Equal(24,token.Length);Assert.Equal(action,challenge.Str("action"));
        await Send(new {op="powerConfirm",rid="invalid",action,token,signature=""});
        Assert.Equal("invalid",(await Receive("powerError")).Str("rid"));
        Assert.False(host.Power.Waiting);
        var signature=Convert.ToBase64String(signer.SignData(PowerProof.Body(pc.Key,phone.Key,action,token),
            HashAlgorithmName.SHA256,DSASignatureFormat.Rfc3279DerSequence));
        await Send(new {op="powerConfirm",rid="approve",action,token,signature});
        Assert.Equal("approve",(await Receive("powerAck")).Str("rid"));
        Assert.True(host.Power.Waiting);
        if(outcome=="phone"){
            await Send(new{op="powerCancel",rid="cancel"});
            Assert.True((await Receive("powerAck")).Is("cancelled"));
            await Send(new{op="powerConfirm",rid="replay",action,token,signature});
            Assert.Equal("replay",(await Receive("powerError")).Str("rid"));
        }else if(outcome=="revoke"){
            host.DevicePolicy(phone.Key,"power",false);
            Assert.Equal("",pc.Current.Paired.Single().PowerKey);
            Assert.False(host.Power.Waiting);
        }else if(outcome=="executeMock"){
            clock.Tick(30000);
            Assert.Equal(action,await result.Task.WaitAsync(ct));
        }
        await Send(new{op="bye"});
        await handler.WaitAsync(ct);
        Assert.False(host.Power.Waiting);
        clock.Tick(60000);
        Assert.Equal(outcome=="executeMock",result.Task.IsCompleted);
    }

    [Fact]
    public void SignatureBindsPairActionAndOneUseChallenge()
    {
        using var ec=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var publicKey=Convert.ToBase64String(ec.ExportSubjectPublicKeyInfo());
        const string token="abcdef0123456789abcdef01";
        string Sign(string pc,string device,string action,string nonce)=>Convert.ToBase64String(ec.SignData(
            Encoding.ASCII.GetBytes($"UmiLink/power/1|{pc}|{device}|{action}|{nonce}"),HashAlgorithmName.SHA256,
            DSASignatureFormat.Rfc3279DerSequence));
        var signature=Sign("PC","DEVICE","lock",token);
        Assert.True(PowerProof.Verify(publicKey,"PC","DEVICE","lock",token,signature));
        Assert.False(PowerProof.Verify(publicKey,"PC","DEVICE","shutdown",token,signature));
        Assert.False(PowerProof.Verify(publicKey,"PC","OTHER","lock",token,signature));
        Assert.False(PowerProof.Verify(publicKey,"OTHER","DEVICE","lock",token,signature));
        Assert.False(PowerProof.Verify(publicKey,"PC","DEVICE","lock",new string('0',24),signature));
        Assert.False(PowerProof.Verify(publicKey,"PC","DEVICE","lock",token,new string('!',90)));
        using var other=ECDsa.Create(ECCurve.NamedCurves.nistP384);
        Assert.False(PowerProof.ValidKey(Convert.ToBase64String(other.ExportSubjectPublicKeyInfo())));
        Assert.False(PowerProof.ValidKey("wrong"));
    }
    [Fact]
    public void LegacyProfilesAndNewPairingsHaveNoPublicOrPowerPrivileges()
    {
        var profile=JsonSerializer.Deserialize<Prefs>("""{"name":"old","paired":[{"kid":"k","name":"Android","added":1}]}""",Json.Options)!;
        var d=Assert.Single(profile.Paired);
        Assert.False(d.Power);Assert.False(d.Internet);Assert.Equal("",d.PowerKey);Assert.Equal("",d.Rendezvous);
        Assert.False(RemoteGateway.ShouldRun(profile));
        Assert.False(RemoteGateway.ShouldRun(profile with{Internet=true}));
        Assert.False(RemoteGateway.ShouldRun(profile with{Internet=true,Paired=[d with{Internet=true}]}));
        var enabled=profile with{Internet=true,Paired=[d with{Internet=true,Provisioned=true,InternetKey=InternetProof.NewKey()}]};
        Assert.True(RemoteGateway.ShouldRun(enabled));
        Assert.False(RemoteGateway.ShouldRun(enabled with {Paused=true}));
        Assert.False(RemoteGateway.ShouldRun(enabled with {Paired=[]}));
        Assert.False(RemoteGateway.ShouldRun(enabled with {Internet=false}));
    }
    [Fact]
    public void DirectoryPayloadOnlyOpensWithTheCorrectPairAndHasLimitedLifetime()
    {
        var locator=RouteDirectory.Create();
        Assert.True(RouteDirectory.Valid(locator));Assert.NotEqual(locator,RouteDirectory.Create());
        var issued=Json.Now;
        const string host="demo-host.trycloudflare.com";
        var value=RouteDirectory.Seal(locator,"server","phone",host,issued);
        Assert.DoesNotContain(host,value);
        var bytes=Convert.FromBase64String(value);
        byte[] plain=new byte[bytes.Length-28];
        using var aes=new AesGcm(Convert.FromBase64String(locator[49..]),16);
        void Open(string phone)=>aes.Decrypt(bytes.AsSpan(0,12),bytes.AsSpan(12,plain.Length),bytes.AsSpan(bytes.Length-16),plain,
            Encoding.ASCII.GetBytes("UmiLink/route/1|server|"+phone));
        Open("phone");
        var read=JsonDocument.Parse(plain).RootElement;
        Assert.Equal(host,read.Str("domain"));Assert.Equal(issued+21_600_000,read.Num("expires"));
        Assert.Equal(4,read.EnumerateObject().Count());
        Assert.ThrowsAny<CryptographicException>(()=>Open("other"));
        bytes[15]^=1;
        Assert.ThrowsAny<CryptographicException>(()=>Open("phone"));
    }
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("pc.localhost")]
    [InlineData("private.local")]
    [InlineData("http://example.com")]
    [InlineData("link.test:123")]
    [InlineData("example.org/user")]
    [InlineData("key@example.net")]
    [InlineData("127.1")]
    [InlineData("x.bad-.host")]
    [InlineData("name.\nexample.com")]
    public void DomainsMustBeWholeDnsNames(string value)
    {
        Assert.Throws<InvalidOperationException>(()=>RouteDirectory.Domain(value));
        Assert.Equal("desk.example.org",RouteDirectory.Domain("Desk.Example.ORG"));
    }
}
