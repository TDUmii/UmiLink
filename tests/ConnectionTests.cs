using System.Net;
using System.Net.Sockets;
using UmiLink;

namespace UmiLink.Tests;

public sealed class ConnectionTests
{
    private static JsonElement El(object value)=>JsonSerializer.SerializeToElement(value,Json.Options);
    private static readonly string Family="OpenAI.Codex_2p2nqsd0c76g0";
    [Fact] public void ResolveTheAppServerFromTheRegisteredDesktopPackageOnly()
    {
        const string name="OpenAI.Codex_26.1.2.0_x64__2p2nqsd0c76g0";
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps",name);
        Assert.Equal(Path.Combine(path,"app","resources","codex.exe"),CodexInstall.Embedded(path,Family,name));
        Assert.Null(CodexInstall.Embedded(path,"Other.Codex_2p2nqsd0c76g0",name));
        Assert.Null(CodexInstall.Embedded(path,Family,name+".old"));
        Assert.Null(CodexInstall.Embedded(path+"-copy",Family,name));
        Assert.Null(CodexInstall.Embedded(@"\\example.invalid\share\"+name,Family,name));
        Assert.Null(CodexInstall.Embedded("relative",Family,name));
    }
    [Fact] public void PersonalQuotaSelectsTheDefaultCodexPoolAndUsesDurationNotPosition()
    {
        var result=PersonalQuota.Parse(El(new{
            accountId="must-never-be-shared",
            rateLimits=new {limitId="other",primary=new {usedPercent=52,windowDurationMins=300}},
            rateLimitsByLimitId=new{codex=new{
                limitId="codex",limitName="hidden-plan",credits=new{balance="private-balance"},
                primary=new {usedPercent=100,windowDurationMins=10080,resetsAt=1_900_000_000},
                secondary=new {usedPercent=12,windowDurationMins=300,resetsAt=1_800_000_000}}}}),1234);
        Assert.NotNull(result);Assert.Equal("personal",result.Source);
        Assert.Equal(88,result.Five);Assert.Equal(0,result.Week);Assert.Equal(1_800_000_000_000,result.FiveReset);
        Assert.Equal(1_900_000_000_000,result.WeekReset);Assert.Empty(result.Accounts);
        var json=JsonSerializer.Serialize(result,Json.Options);
        Assert.DoesNotContain("must-never",json);Assert.DoesNotContain("hidden-plan",json);Assert.DoesNotContain("private-balance",json);
    }
    [Fact] public void UnknownProvidersAndWindowsNeverGetInventedValues()
    {
        foreach(var info in new object[]{
           new{},new{primary=new{usedPercent=2,windowDurationMins=1440}},
           new{primary=new{usedPercent=103,windowDurationMins=300}},
           new{primary=new{usedPercent=-1,windowDurationMins=300}},
           new{limitId="other",primary=new{usedPercent=22,windowDurationMins=300}},
           new{primary=new{usedPercent="??",windowDurationMins=300}}})
            Assert.Null(PersonalQuota.Parse(El(new{rateLimits=info}),1));
        var one=PersonalQuota.Parse(El(new{rateLimits=new{primary=new{usedPercent=45,windowDurationMins=10080}}}),22);
        Assert.Equal(55,one?.Week);Assert.Null(one?.Five);
    }
    [Fact] public async Task CockpitHasPriorityAndLoginChangesDiscardPreviousPersonalSamples()
    {
        using var root=new Scratch();
        using var data=new CockpitStats(root.Path);
        int reads=0;
        data.Personal=()=>Task.FromResult(++reads==1?PersonalQuota.Parse(El(new{rateLimits=new{
            primary=new{usedPercent=13,windowDurationMins=300}}}),1):null);
        Assert.Equal(87,(await data.Resolve(1)).Five);
        Assert.Equal(87,(await data.Resolve(3000)).Five);
        Assert.Equal(1,reads);
        data.Recheck();
        Assert.False((await data.Resolve(4000)).Available);
        Assert.Equal(2,reads);
        root.Db("codex_accounts.sqlite","CREATE TABLE summaries(account_id TEXT,position INTEGER,source INTEGER);INSERT INTO summaries VALUES('test',1,0);");
        root.Db("codex-quota-history-v1.sqlite","CREATE TABLE quota_samples(account_id TEXT,short_remaining INTEGER,weekly_remaining INTEGER,observed_at INTEGER);INSERT INTO quota_samples VALUES('test',75,26,1);");
        var sample=await data.Resolve(180000);
        Assert.Equal("all",sample.Source);Assert.Equal(75,sample.Five);Assert.Equal(2,reads);
    }
    [Fact] public void InlineMediaNeverLeaksIntoDeltasEvenWhenTheHeaderIsSplit()
    {
        const string plain="Thử đoạn văn data:7 và một video ";
        foreach(var header in new[]{"data:image/png;base64,","DATA:video/mp4;base64,"}){
            string message=plain+header+"RmlsZUFzc2V0";
            for(int i=0;i<=message.Length;i++){
                var stream=new MediaDeltas();
                Assert.Equal(plain,stream.Feed("chat","item",message[..i])+stream.Feed("chat","item",message[i..]));
                Assert.Equal("",stream.Feed("chat","item","more private bytes"));
                Assert.Equal("ok",stream.Feed("other","item","ok"));
                stream.Complete("chat","item");Assert.Equal("next",stream.Feed("chat","item","next"));
            }
            var split=new MediaDeltas();
            Assert.Equal(plain,string.Concat(message.Select(c=>split.Feed("one","msg",c.ToString()))));
        }
    }
    [Fact] public async Task RapidFollowUpsSerializeInputOnlyForTheSameConversation()
    {
        var guard=new SteerLane();
        var gate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var seen=new List<int>();
        var first=guard.TryRun("A",async()=>{await gate.Task;seen.Add(1);return "steered";})!;
        var other=guard.TryRun("B",()=>Task.FromResult("accepted"))!;
        var next=Enumerable.Range(2,5).Select(i=>guard.TryRun("A",()=>{seen.Add(i);return Task.FromResult("steered");})!).ToArray();
        Assert.Null(guard.TryRun("A",()=>Task.FromResult("extra")));
        Assert.Equal("accepted",await other.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(guard.Busy("A"));Assert.False(guard.Busy("B"));Assert.Empty(seen);
        gate.SetResult();await Task.WhenAll(next.Append(first)).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(Enumerable.Range(1,6),seen);Assert.False(guard.Any);
        Assert.Equal("review",await guard.TryRun("A",()=>throw new IOException())!);
        Assert.False(guard.Any);
    }
    [Fact]
    public void CachedQuotaAcceptsOnlyTheMatchingPlatformAccountAndRealWindow()
    {
        const long now=1800000000000;
        var data=El(new{platform="codex",accountId="sample-id",quota=new{data=new{
            hourly=new{windowMinutes=300,resetAt=now/1000+100,remainingPercent=81},
            weekly=new{windowMinutes=10080,resetAt=now/1000+510000,remainingPercent=11},
            unrelated="not-shared"}}});
        Assert.Null(CockpitStats.ParseReset(data,"other",now));
        var v=CockpitStats.ParseReset(data,"sample-id",now);
        Assert.Equal(now+100000,v!.Five);Assert.Equal(now+510000000,v.Week);
        Assert.Equal(81,v.FiveRemaining);Assert.Equal(11,v.WeekRemaining);
        var dump=JsonSerializer.Serialize(v);
        Assert.DoesNotContain("not-shared",dump);Assert.DoesNotContain("sample-id",dump);
        foreach(var invalid in new object[]{
            new{windowMinutes=60,resetAt=1800000010},new{windowMinutes=300,resetAt=0},
            new{windowMinutes=300,resetAt=long.MaxValue},new{windowMinutes=300,resetAt=1800500000},
            new{windowMinutes=300,resetAt="1800000010"}})
            Assert.Null(CockpitStats.ParseReset(El(new{platform="codex",accountId="one",quota=new{data=new{hourly=invalid}}}),"one",now));
    }
    [Fact]
    public async Task CockpitResetsFollowKeysAcrossReordersWithoutMixingRowsOrAccounts()
    {
        using var scratch=new Scratch();
        scratch.Db("codex_accounts.sqlite","CREATE TABLE summaries(account_id TEXT,position INTEGER,source INTEGER);INSERT INTO summaries VALUES('fixture-A',1,0),('fixture-B',2,0),('fixture-C',3,0);");
        scratch.Db("codex-quota-history-v1.sqlite","CREATE TABLE quota_samples(account_id TEXT,short_remaining INTEGER,weekly_remaining INTEGER,observed_at INTEGER);INSERT INTO quota_samples VALUES('fixture-A',51,61,4),('fixture-B',52,62,5),('fixture-C',53,63,6);");
        using var stats=new CockpitStats(scratch.Path);
        const long now=1800000000000;
        int reads=0;
        stats.CachedReset=(key,_)=>{
            Interlocked.Increment(ref reads);
            if(key=="fixture-C")throw new IOException("cache unavailable");
            return Task.FromResult<CockpitStats.ResetInfo?>(key=="fixture-A"?
                new(now+120000,now+1100000,51,61):new(now+180000,now+1200000,52,99));
        };
        var first=await stats.Resolve(now);
        Assert.Equal(3,reads);Assert.Equal(156,first.Five);Assert.Equal(186,first.Week);
        Assert.Equal(now+120000,first.Accounts[0].FiveReset);
        Assert.Equal(now+1100000,first.Accounts[0].WeekReset);
        Assert.Equal(now+180000,first.Accounts[1].FiveReset);
        Assert.Equal(0,first.Accounts[1].WeekReset);Assert.Equal(0,first.Accounts[2].FiveReset);
        scratch.Db("codex_accounts.sqlite","UPDATE summaries SET position=4-position;");
        var second=await stats.Resolve(now+2000);
        Assert.Equal(3,reads);Assert.Equal(now+120000,second.Accounts[2].FiveReset);
        Assert.Equal(0,second.Accounts[0].FiveReset);
        Assert.DoesNotContain("fixture",JsonSerializer.Serialize(second,Json.Options));
        await stats.Resolve(now+122000);Assert.Equal(5,reads);
    }
    [Fact] public async Task UsbAcceptsNewClientsAfterIdleAndMoreThanOneBacklogOfAbandonedProbes()
    {
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(18));
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start(12);
        var endpoint=(IPEndPoint)listener.LocalEndpoint;
        var handled=0;
        var serving=Task.Factory.StartNew(()=>LinkServer.AcceptUsb(listener,()=>true,client=>{
            using(client){
                Assert.True(client.Client.Blocking);
                Interlocked.Increment(ref handled);
                try{client.GetStream().WriteByte(42);}catch(IOException){/* probe already gone */}
            }
        },stop.Token),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        try{
            for(int cycle=0;cycle<3;cycle++){
                // Each gap exceeds the former 1.4 s cancellation interval.
                await Task.Delay(1550,stop.Token);
                for(int n=0;n<20;n++){
                    using var phone=new TcpClient();
                    await phone.ConnectAsync(endpoint,stop.Token);
                    if(n%4==3){
                        var data=new byte[1];
                        await phone.GetStream().ReadExactlyAsync(data,stop.Token);
                        Assert.Equal(42,data[0]);
                    }
                }
            }
            Assert.Equal(60,Volatile.Read(ref handled));
        }finally{
            stop.Cancel();
            await serving.WaitAsync(TimeSpan.FromSeconds(4));
        }
    }
    [Fact] public async Task UsbRechecksPolicyBeforeHandingOffAndClosesRejectedClients()
    {
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start(12);
        using var phone=new TcpClient();
        await phone.ConnectAsync((IPEndPoint)listener.LocalEndpoint,stop.Token);
        int checks=0,delivered=0;
        LinkServer.AcceptUsb(listener,()=>++checks==1,client=>{delivered++;client.Dispose();},stop.Token);
        Assert.Equal(2,checks);
        Assert.Equal(0,delivered);
        Assert.Equal(0,await phone.GetStream().ReadAsync(new byte[1],stop.Token));
    }
    [Fact] public async Task UsbWorkerExitsWhenDisabledWithoutAnyNewConnections()
    {
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(6));
        using var started=new ManualResetEventSlim();
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start(12);
        int enabled=1;
        var serving=Task.Factory.StartNew(()=>LinkServer.AcceptUsb(listener,()=>{
            started.Set();return Volatile.Read(ref enabled)==1;
        },client=>{client.Dispose();Assert.Fail("Unexpected handoff.");},stop.Token),CancellationToken.None,
            TaskCreationOptions.LongRunning,TaskScheduler.Default);
        Assert.True(started.Wait(TimeSpan.FromSeconds(3)));
        Interlocked.Exchange(ref enabled,0);
        await serving.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.False(stop.IsCancellationRequested);
    }
    [Fact] public async Task WifiBeaconsContinueAcrossQuietPeriodsAndAcceptLateReplies()
    {
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var phone=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        using var host=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        var target=(IPEndPoint)phone.Client.LocalEndPoint!;
        var reply=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var run=LinkServer.DiscoveryLoop(host,()=>true,async()=>{
            await host.SendAsync(new byte[]{1},target,stop.Token);
        },p=>reply.TrySetResult(p.Buffer[0]),TimeSpan.FromMilliseconds(65),stop.Token);
        try{
            for(int i=0;i<16;i++){
                var packet=await phone.ReceiveAsync(stop.Token);
                Assert.Equal(1,Assert.Single(packet.Buffer));
                if(i==12)await phone.SendAsync(new byte[]{42},packet.RemoteEndPoint,stop.Token);
            }
            Assert.Equal(42,await reply.Task.WaitAsync(stop.Token));
        }finally{
            stop.Cancel();
            await run.WaitAsync(TimeSpan.FromSeconds(3));
        }
    }
    [Fact] public async Task WifiShutdownDoesNotWaitForTheNextBeaconOrLeakTheReceiveSocket()
    {
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var host=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        int calls=0;
        var run=LinkServer.DiscoveryLoop(host,()=>true,()=>{
            calls++;return Task.CompletedTask;
        },_=>Assert.Fail("Unexpected packet."),TimeSpan.FromMinutes(5),stop.Token);
        Assert.False(run.IsCompleted);
        stop.Cancel();
        await run.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(1,calls);
        await Assert.ThrowsAsync<ObjectDisposedException>(async()=>await host.ReceiveAsync());
    }
    [Fact] public async Task WifiIgnoresReplyAfterTheAdapterIsDisabled()
    {
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(8));
        using var host=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        using var phone=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        int enabled=1,processed=0;
        var dest=(IPEndPoint)host.Client.LocalEndPoint!;
        var run=LinkServer.DiscoveryLoop(host,()=>Volatile.Read(ref enabled)!=0,
            ()=>Task.CompletedTask,_=>processed++,TimeSpan.FromSeconds(5),stop.Token);
        Interlocked.Exchange(ref enabled,0);
        await phone.SendAsync(new byte[]{2},dest,stop.Token);
        await run.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(0,processed);
    }
}
