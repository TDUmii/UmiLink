using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using UmiLink;

namespace UmiLink.Tests;

public sealed partial class PairAndRemoteTests
{
    [Fact]
    public async Task CongestedHistoryDoesNotDisconnectThePhoneOrBlockMessagesAndAnswers()
    {
        using var home=new Scratch();using var identity=new Storage(home.Path);
        using var timeout=new CancellationTokenSource(10000);
        var ct=timeout.Token;
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start(1);
        using var client=new TcpClient();
        await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint,ct);
        using var accepted=await listener.AcceptTcpClientAsync(ct);
        using var server=new SslStream(accepted.GetStream());
        using var phone=new SslStream(client.GetStream(),false,(_,cert,_,_)=>cert!=null&&Json.Fingerprint(cert)==identity.Key);
        await Task.WhenAll(server.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{ServerCertificate=identity.Cert},ct),
            phone.AuthenticateAsClientAsync(new SslClientAuthenticationOptions{TargetHost="umi.test",
                EnabledSslProtocols=SslProtocols.Tls12|SslProtocols.Tls13,CertificateRevocationCheckMode=X509RevocationMode.NoCheck},ct));
        using var wire=new Wire(accepted,server,"test","Test","usb");
        var hold=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var messages=new List<string>();
        var received=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var decision=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var receipt=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task Send(object p)=>Wire.Write(phone,Json.Bytes(p),ct);
        var run=wire.Run(p=>{
            var op=p.Str("op");
            if(op=="read")return hold.Task;
            if(op=="decision")decision.TrySetResult();
            if(op=="deliveryStatus")receipt.TrySetResult();
            if(op is "send" or "steer"){
                messages.Add(p.Str("rid"));
                if(messages.Count==2)received.TrySetResult();
            }
            return Task.CompletedTask;
        });
        try{
            for(int i=0;i<13;i++)await Send(new{op="read",rid="read"+i});
            await Send(new{op="send",rid="first"});await Send(new{op="steer",rid="second"});
            await Send(new{op="decision",rid="answer"});
            await Send(new{op="deliveryStatus",rid="receipt"});
            while(true){
                var reply=await Wire.Read(phone,ct);
                if(reply.Str("kind")=="ping"){await Send(new{op="pong",id=reply.Num("id")});continue;}
                Assert.Equal("error",reply.Str("kind"));Assert.Equal("read12",reply.Str("rid"));break;
            }
            await Task.WhenAll(received.Task,decision.Task,receipt.Task).WaitAsync(ct);
            Assert.Equal(new[]{"first","second"},messages);Assert.True(wire.Open);
        }finally{
            hold.TrySetResult();
            if(wire.Open)await Send(new{op="bye"});
            await run.WaitAsync(ct);
        }
    }
}
