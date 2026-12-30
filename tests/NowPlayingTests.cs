using UmiLink;
using Xunit.Abstractions;

namespace UmiLink.Tests;

public sealed partial class PairAndRemoteTests
{
    [Theory]
    [InlineData("usb",true,true,true,true,true)]
    [InlineData("remote",true,true,true,true,false)]
    [InlineData("usb",false,true,true,true,false)]
    [InlineData("usb",true,false,true,true,false)]
    [InlineData("usb",true,true,false,true,false)]
    [InlineData("usb",true,true,true,false,false)]
    public async Task MusicIsPulledOnlyForALocalAuthorizedWidget(string via,bool audio,bool metrics,bool permission,bool ask,bool expected)
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        var key=InternetProof.NewKey();
        pc.Change(s=>s with{ShareMonitor=metrics,ShareNowPlaying=permission,Internet=true,
            Paired=[new Trust(phone.Key,"Test",1,Internet:true,InternetKey:key,Provisioned:true,Audio:audio)]});
        var reads=0;
        var music=new NowPlaying{Source=()=>{
            Interlocked.Increment(ref reads);
            return Task.FromResult(new TrackInfo("playing","Test fixture","Artist",13,200));
        }};
        using var engine=new CodexEngine(pc);
        using var server=new LinkServer(pc,engine,transport:new Route()){Audio=new DeskAudio(),Music=music};
        using var wire=new Connection();await wire.Open(server,phone,pc,via);
        await wire.Send(new{op="connect",host=server.Id,controls=true,boundInternet=true,monitor=true});
        if(via=="remote"){
            var challenge=await wire.Next("remoteProof");
            await wire.Send(new{op="remoteProof",proof=Proof(key,pc.Key,phone.Key,challenge.Str("nonce"))});
        }
        var options=(await wire.Next("controls")).Get("monitor");
        Assert.Equal(expected||!ask,options.Is("music"));
        var scope=options.Str("scope");var rid=Guid.NewGuid();
        await wire.Send(new{op="monitorRead",scope,rid,music=ask});
        var sample=await wire.Next("monitorSample");
        Assert.DoesNotContain("Test fixture",sample.GetRawText());
        if(expected){
            var reply=await wire.Next("monitorMusic");
            Assert.Equal(rid.ToString(),reply.Str("rid"));Assert.Equal(scope,reply.Str("scope"));
            Assert.Equal("Test fixture",reply.Get("music").Str("title"));Assert.Equal(200,reply.Get("music").Num("duration"));
            Assert.Equal(1,reads);
        }else{
            await Task.Delay(90);
            Assert.Equal(0,reads);
        }
    }
    [Fact] public async Task RevokingAudioBeforeMetadataArrivesDropsTheLateReply()
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        pc.Change(s=>s with{Paired=[new Trust(phone.Key,"Test",1,Audio:true)]});
        var reading=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending=new TaskCompletionSource<TrackInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
        var music=new NowPlaying{Source=()=>{reading.TrySetResult();return pending.Task;}};
        using var engine=new CodexEngine(pc);using var server=new LinkServer(pc,engine){Audio=new DeskAudio(),Music=music};
        using var wire=new Connection();await wire.Open(server,phone,pc);
        await wire.Send(new{op="connect",host=server.Id,controls=true,monitor=true});
        var scope=(await wire.Next("controls")).Get("monitor").Str("scope");
        await wire.Send(new{op="monitorRead",scope,rid=Guid.NewGuid(),music=true});
        await wire.Next("monitorSample");await reading.Task.WaitAsync(TimeSpan.FromSeconds(3));
        server.DevicePolicy(phone.Key,"audio",false);
        Assert.False((await wire.Next("controls")).Get("monitor").Is("music"));
        pending.SetResult(new TrackInfo("playing","Private title"));
        await Task.Delay(710);
        await wire.Send(new{op="monitorRead",scope,rid=Guid.NewGuid(),music=true});
        while(true){
            var reply=await wire.Next();
            Assert.NotEqual("monitorMusic",reply.Str("kind"));Assert.DoesNotContain("Private title",reply.GetRawText());
            if(reply.Str("kind")=="monitorSample")break;
        }
    }
    [Fact] public async Task ACompactMusicOnlyGridDoesNotIssueAudioOrScreenshotTickets()
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        pc.Change(s=>s with{Paired=[new Trust(phone.Key,"Demo",1,Audio:true,Screenshot:true)]});
        using var engine=new CodexEngine(pc);
        using var server=new LinkServer(pc,engine){Audio=new DeskAudio(),Music=new NowPlaying{Source=()=>Task.FromResult(TrackInfo.Idle)}};
        using var wire=new Connection();await wire.Open(server,phone,pc);
        await wire.Send(new{op="connect",host=server.Id,controls=true,monitor=true,screenshot=true});
        var scope=(await wire.Next("controls")).Get("monitor").Str("scope");
        await wire.Send(new{op="monitorRead",scope,rid=Guid.NewGuid(),metrics=false,audio=false,screenshot=false,music=true});
        var sample=await wire.Next("monitorSample");
        foreach(string key in new[]{"vitals","audio","shotTicket"})Assert.Equal(JsonValueKind.Null,sample.Get(key).ValueKind);
        Assert.Equal("idle",(await wire.Next("monitorMusic")).Get("music").Str("state"));
    }
}

public sealed class NowPlayingTests(ITestOutputHelper log)
{
    [Fact] public void CaptionsAreBoundedPlainTextAndNeverFileOrMediaLinks()
    {
        Assert.Empty(TrackInfo.Caption(@"Q:\Example\file.mp3"));
        Assert.Empty(TrackInfo.Caption("https://example.org/?token=redacted"));
        Assert.Empty(TrackInfo.Caption("/home/sample.mp3"));
        Assert.Equal("Một ngày",TrackInfo.Caption("\tMột\r\n ngày \u202e"));
        Assert.Equal(new string('x',159),TrackInfo.Caption(new string('x',159)+"🧩"));
        Assert.Empty(TrackInfo.Caption(new string('x',5000)));
    }
    [Fact] public void TimelineRespectsPauseSpeedAndLiveStreams()
    {
        var track=new TrackInfo("playing","Demo");
        Assert.Equal(18,track.WithTiming(12,50,4,1.5).Position);
        Assert.Equal(50,track.WithTiming(41,50,30,1).Position);
        Assert.Equal(12,(track with{State="paused"}).WithTiming(12,50,20,1).Position);
        Assert.Null(track.WithTiming(4,0,20,1).Duration);
        Assert.Null(track.WithTiming(double.NaN,45,0,1).Position);
    }
    [Fact] public async Task ABlockedPlayerCannotStartParallelReadsOrHoldTelemetry()
    {
        var waiting=new TaskCompletionSource<TrackInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
        int n=0;
        var reader=new NowPlaying{Source=()=>{Interlocked.Increment(ref n);return waiting.Task;}};
        var result=await Task.WhenAll(reader.Read(),reader.Read(),reader.Read());
        Assert.All(result,value=>Assert.Equal(TrackInfo.Unavailable,value));Assert.Equal(1,n);
        waiting.SetResult(TrackInfo.Idle);
    }
    [Fact] public async Task ReadOnlyWindowsMediaProbe()
    {
        if(Environment.GetEnvironmentVariable("UMI_TEST_MEDIA_READ")!="1")return;
        var song=await new NowPlaying().Read();
        log.WriteLine("Windows media status {0}, has title {1}, has artist {2}, has timing {3}",
            song.State,song.Title.Length>0,song.Artist.Length>0,song.Duration!=null);
        Assert.Contains(song.State,new[]{"playing","paused","idle"});
    }
}
