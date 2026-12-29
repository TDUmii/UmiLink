using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using UmiLink;

namespace UmiLink.Tests;

public sealed class TerminalTests
{
    private static JsonElement El(object value)=>JsonSerializer.SerializeToElement(value,Json.Options);
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("x\nGet-Date")]
    [InlineData("Get-Date\u202eabc")]
    [InlineData("\tuname")]
    [InlineData("a\u2028b")]
    public void RejectInvisibleOrMultipleCommandLines(string text)
    {
        Assert.False(UserTerminal.Valid(text));
        Assert.False(UserTerminal.Valid(new string('Z',1201)));
        Assert.True(UserTerminal.Valid("Get-Date"));
    }
    [Theory]
    [InlineData("deny")]
    [InlineData("revoke")]
    [InlineData("once")]
    [InlineData("android")]
    public async Task TerminalConsentIsScopedToOneCommandAndTheAuthenticatedPeer(string which)
    {
        using var pcFolder=new Scratch();
        using var phoneFolder=new Scratch();
        using var pc=new Storage(pcFolder.Path);
        using var phone=new Storage(phoneFolder.Path);
        pc.Change(p=>p with{Paired=[new Trust(phone.Key,"Android",Json.Now)]});
        using var engine=new CodexEngine(pc);
        using var host=new LinkServer(pc,engine);
        using var deadline=new CancellationTokenSource(20000);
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
        var approved=new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var localResult=new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var dismissed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int decisions=0;
        host.Terminal.Local+=packet=>{
            var item=El(packet);
            if(item.Str("kind")=="terminalConsent"){Interlocked.Increment(ref decisions);approved.TrySetResult(item);}
            if(item.Str("kind")=="terminalDismiss")dismissed.TrySetResult();
            if(item.Str("kind")=="terminalResult")localResult.TrySetResult(item);
        };
        await Send(new {op="connect",host=host.Id,controls=true,terminal=true,name="test"});
        await Receive("welcome");
        Assert.False((await Receive("controls")).Is("terminal"));
        var rid=Guid.NewGuid().ToString();
        const string command="Write-Output 'Umi test 42'";
        await Send(new {op="terminalRun",rid,command});
        var unavailable=await Receive("terminalResult",p=>p.Str("rid")==rid);
        Assert.NotEmpty(unavailable.Str("message"));Assert.False(host.Terminal.Busy);Assert.Equal(0,decisions);
        host.DevicePolicy(phone.Key,"terminal",true);
        await Receive("controls",p=>p.Is("terminal"));
        if(which=="android"){
            host.RunOnPhone(El(new{kid=phone.Key,rid,command="uname -m"}));
            var ask=await Receive("terminalRequest");
            Assert.Equal("uname -m",ask.Str("command"));
            await Send(new{op="terminalResult",rid,ticket="invalid",exitCode=0,output="wrong response"});
            await Send(new{op="terminalResult",rid=Guid.NewGuid().ToString(),ticket=ask.Str("ticket"),exitCode=0,output="stale"});
            await Send(new{op="terminalResult",rid,ticket=ask.Str("ticket"),exitCode=0,output="x86_64"});
            Assert.Equal("x86_64",(await localResult.Task.WaitAsync(ct)).Str("output"));
        }else{
            await Send(new {op="terminalRun",rid,command});
            if(!UserTerminal.StandardUser()){
                Assert.NotEmpty((await Receive("terminalResult")).Str("message"));
                Assert.Equal(0,decisions);return;
            }
            var ask=await approved.Task.WaitAsync(ct);
            Assert.Equal(command,ask.Str("command"));Assert.True(host.Terminal.Busy);
            string ticket=ask.Str("ticket");Assert.NotEmpty(ticket);
            await Send(new{op="terminalDecision",ticket,accept=true});
            var other=Guid.NewGuid().ToString();
            await Send(new{op="terminalRun",rid=other,command="Get-Date"});
            Assert.NotEmpty((await Receive("terminalResult",p=>p.Str("rid")==other)).Str("message"));
            Assert.False(dismissed.Task.IsCompleted);
            await host.Terminal.Decide("stale",true);Assert.True(host.Terminal.Busy);
            if(which=="revoke"){
                host.DevicePolicy(phone.Key,"terminal",false);
                await Receive("controls",p=>!p.Is("terminal"));
                await dismissed.Task.WaitAsync(ct);
            }else{
                await host.Terminal.Decide(ticket,which=="once");
                var answer=await Receive("terminalResult",p=>p.Str("rid")==rid);
                if(which=="once"){
                    Assert.Equal("Umi test 42",answer.Str("output"));Assert.Equal(0,answer.Num("exitCode"));
                }else{Assert.NotEmpty(answer.Str("message"));Assert.Empty(answer.Str("output"));}
            }
            await host.Terminal.Decide(ticket,true);Assert.Equal(1,decisions);
        }
        Assert.False(host.Terminal.Busy);
        tls.Close();await handler.WaitAsync(ct);
    }
}
