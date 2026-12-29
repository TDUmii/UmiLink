using System.Diagnostics;
using System.Runtime.InteropServices;
using UmiLink;
using Xunit.Abstractions;

namespace UmiLink.Tests;

public sealed class MonitorTests(ITestOutputHelper log)
{
    [Fact] public void ColdCountersAndWakeHaveNoFabricatedReading()
    {
        var a=new SensorReading {Tick=1000,Kernel=500,User=500,Idle=250,Generation=4,Rx=2500,Tx=770,Battery=-1,Mains=-1};
        var stats=PcVitals.Between(default,a);
        Assert.Null(stats.Cpu);Assert.Null(stats.Down);Assert.Null(stats.Battery);
        var b=a;b.Tick+=1000;b.Kernel+=70;b.User+=30;b.Idle+=60;b.Rx+=1500;b.Tx+=2;
        stats=PcVitals.Between(a,b);
        Assert.Equal(40,stats.Cpu);Assert.Equal(1500,stats.Down);Assert.Equal(2,stats.Up);
        b.Generation++;Assert.Null(PcVitals.Between(a,b).Down);
        b.Generation--;b.Tx=1;Assert.Null(PcVitals.Between(a,b).Up);
        b.Tick+=15100;Assert.Null(PcVitals.Between(a,b).Cpu);Assert.Null(PcVitals.Between(a,b).Down);
        b.Tick=800;Assert.Null(PcVitals.Between(a,b).Cpu);
    }

    [Fact] public void ReadOnlySensorsReturnConsistentPhysicalUnits()
    {
        Assert.Equal(96,Marshal.SizeOf<SensorReading>());
        var managed=PcSensors.Managed();
        Assert.True(managed.Ram>0&&managed.Drive>0&&managed.Kernel>0);
        if(PcSensors.Bundled){
            Assert.True(PcSensors.Native(out var native));
            Assert.Equal(managed.Ram,native.Ram);Assert.Equal(managed.Drive,native.Drive);
            Assert.True(native.Kernel>=managed.Kernel&&native.Idle>=managed.Idle);
            Assert.InRange(native.Available,1UL,native.Ram);
            Assert.InRange(native.Free,0UL,native.Drive);
            Assert.InRange(native.Battery,-1,100);
        }
        var sensor=new PcSensors();
        Assert.Same(sensor.Read(),sensor.Read());
    }

    [Fact] public async Task VerifyTheFirstRunDownloadOnDemand()
    {
        if(Environment.GetEnvironmentVariable("UMI_CHECK_CONNECTOR_DOWNLOAD")!="1")return;
        using var scratch=new Scratch();
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(150));
        var path=TunnelProcess.PathFor(scratch.Path);
        Assert.False(File.Exists(path));
        Assert.Equal(path,await TunnelProcess.Ensure(scratch.Path,stop.Token));
        await using var file=File.OpenRead(path);
        Assert.Equal(TunnelProcess.Sha,Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(file,stop.Token)));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!,"*.part"));
        log.WriteLine("Downloaded and verified {0} bytes. No listener or external tunnel was started.",file.Length);
    }

    [Fact] public void FreshPcDiagnosticsNeverEchoConnectorOrPathDetails()
    {
        const string sensitive="private local path and address";
        foreach(var error in new Exception[]{new IOException(sensitive),new UnauthorizedAccessException(sensitive),
            new System.Net.Http.HttpRequestException(sensitive),new InvalidDataException(sensitive)}){
            var hint=RemoteGateway.Failure(error,false);
            Assert.NotEmpty(hint);Assert.DoesNotContain(sensitive,hint);
        }
        Assert.Contains("TCP 7844",RemoteGateway.Failure(new TimeoutException(),false));
        Assert.Contains("tên miền riêng",RemoteGateway.Failure(new IOException(),true));
    }

    [Fact] public void DesignUsesOnlyLocalPresetsAndLiteralRgbValues()
    {
        foreach(var style in new[]{"orbit","wave","led","type","clock"}){
            var d=new DeskDesign(style,"#10203F","#123abc","#CC12FF");
            Assert.Equal(d,DeskDesign.Parse(JsonSerializer.SerializeToElement(d,Json.Options)));
        }
        foreach(var invalid in new[]{"red","url(value)","#45678A1","#F00","#R91000","#FFFFFF\n",""}){
            var d=DeskDesign.Default with{Primary=invalid};
            Assert.Equal(DeskDesign.Default,DeskDesign.Safe(d));
            Assert.Throws<InvalidOperationException>(()=>DeskDesign.Parse(JsonSerializer.SerializeToElement(d,Json.Options)));
        }
        Assert.Equal(DeskDesign.Default,DeskDesign.Safe(DeskDesign.Default with{Layout="style=hidden"}));
        Assert.Equal(DeskDesign.Default,DeskDesign.Safe(null));
    }

    [Fact] public void VolumeAndMuteHaveStrictIndependentTypes()
    {
        static AudioChange? Parse(string target,object value)=>AudioChange.Parse(JsonSerializer.SerializeToElement(new{target,value}));
        Assert.Null(Parse("volume",101));Assert.Null(Parse("volume",-1));Assert.Null(Parse("volume",5.2));
        Assert.Null(Parse("volume","30"));Assert.Null(Parse("volume",true));Assert.Null(Parse("mic",0));
        Assert.Null(Parse("speaker","true"));Assert.Null(Parse("micVolume",true));Assert.Null(Parse("run",false));
        Assert.Equal(0,Parse("volume",0)?.Value);Assert.Equal(100,Parse("volume",100)?.Value);
        Assert.True(Parse("mic",true)!.Capture);Assert.False(Parse("speaker",false)!.Capture);
    }

    [Fact] public void NoEndpointIdentifiersOnTheWireAndGestureCannotReplay()
    {
        var snap=new AudioSnapshot(new("local-speaker",true,75),new("local-mic",false,0));
        var session=new MonitorSession();
        Assert.True(session.Accept(false,1));Assert.False(session.Accept(false,600));Assert.True(session.Accept(false,1001));
        Assert.True(session.Accept(true,1001));Assert.False(session.Accept(true,1010));
        var token=session.Observe(snap,"1",1000);
        Assert.DoesNotContain("local-",JsonSerializer.Serialize(snap.View(token)));
        Assert.Null(session.Take(token,"2",1100));
        Assert.Null(new MonitorSession().Take(token,"1",1100));
        Assert.Equal(snap,session.Take(token,"1",1100));Assert.Null(session.Take(token,"1",1200));
        token=session.Observe(snap,"1",1300);Assert.Null(session.Take(token,"1",14000));
        token=session.Observe(snap,"1",14000);var later=snap with{Mic=new("headset",false,0)};
        Assert.NotEqual(token,session.Observe(later,"1",15000));Assert.Null(session.Take(token,"1",15100));
    }

    [Fact] public void CoreAudioIsReadOnlyUnlessTheFinalPolicyStillAllowsTheGesture()
    {
        var audio=new WindowsAudio();
        var before=audio.Read();
        log.WriteLine("Speaker available {0}, mic available {1}",before.Speaker!=null,before.Mic!=null);
        foreach(var target in new[]{"speaker","mic","volume"}){
            var endpoint=target=="mic"?before.Mic:before.Speaker;
            if(endpoint==null)continue;
            var change=new AudioChange(target,target=="volume"?endpoint.Volume:endpoint.Muted?1:0);
            bool requested=false;
            Assert.False(audio.Apply(change,before,_=>{requested=true;return false;}));
            Assert.True(requested);
        }
    }

    [Fact] public void MeasureBothCollectorsOnDemand()
    {
        if(Environment.GetEnvironmentVariable("UMI_MEASURE_SENSORS")!="1")return;
        Assert.True(PcSensors.Bundled);
        static SensorReading Rust()=>PcSensors.Native(out var result)?result:throw new InvalidOperationException();
        static (double micros,long bytes) Run(Func<SensorReading> read,int count){
            ulong total=0;
            var before=GC.GetAllocatedBytesForCurrentThread();
            var stamp=Stopwatch.GetTimestamp();
            for(var i=0;i<count;i++)total+=read().Available;
            var time=Stopwatch.GetElapsedTime(stamp);
            var allocated=GC.GetAllocatedBytesForCurrentThread()-before;
            Assert.True(total>0);
            return(time.TotalMicroseconds/count,allocated/count);
        }
        Run(Rust,12);Run(PcSensors.Managed,12);
        for(int pass=0;pass<6;pass++){
            foreach(bool native in new[]{pass%2==0,pass%2!=0}){
                var result=Run(native?Rust:PcSensors.Managed,125);
                log.WriteLine("{0} {1:F1} us / {2} managed bytes",native?"Rust":"Managed",result.micros,result.bytes);
            }
        }
    }
}
