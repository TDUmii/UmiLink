using System.Security.Cryptography;
using UmiLink;

namespace UmiLink.Tests;

public sealed partial class PairAndRemoteTests
{
    private sealed class YogaCable
    {
        public string Serial="YOGA_TEST_01";
        public string Model="Lenovo YB1-X90F";
        public string State="Awake";
        public bool Multiple,Offline,NoEffect;
        public int Writes;
        public Action? OnRead;
        public Task<string> Run(string[] args,CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            switch(string.Join(' ',args)){
                case "-d get-serialno":
                    if(Offline)throw new IOException("device not found, private serial: "+Serial);
                    if(Multiple)throw new IOException("more than one device");
                    return Task.FromResult(Serial);
                case "devices -l":return Task.FromResult(
                    "List of devices attached\r\nemulator-5554 device model:Lenovo_YB1_X90F device:yeti transport_id:9\r\n"+
                    "192.0.2.2:5555 device model:Lenovo_YB1_X90F device:yeti transport_id:6\r\n"+
                    Serial+"       device product:yeti_10_row_wifi model:Lenovo_YB1_X90F device:yeti transport_id:12\r\n");
                case "-t 12 get-serialno":return Task.FromResult(Serial);
                case "-t 12 shell getprop ro.product.model":return Task.FromResult(Model);
                case "-t 12 shell dumpsys power":
                    OnRead?.Invoke();
                    return Task.FromResult($"  mWakefulness={State}\r\n  mIsPowered=true\r\nDisplay Power: state={(State=="Asleep"?"OFF":"ON")}\r\n");
                case "-t 12 shell input keyevent 223":
                    Interlocked.Increment(ref Writes);if(!NoEffect)State="Asleep";
                    return Task.FromResult("");
                default:throw new Exception("Unexpected ADB command");
            }
        }
    }

    [Theory]
    [InlineData("  mWakefulness=Awake\nDisplay Power: state=ON","awake")]
    [InlineData("  mWakefulness=Asleep\r\n  mIsPowered=true\r\nDisplay Power: state=OFF","asleep")]
    [InlineData("mWakefulness=Dozing\nDisplay Power: state=OFF","asleep")]
    [InlineData("mWakefulness=Dreaming","awake")]
    [InlineData("mWakefulness=Asleep\nDisplay Power: state=ON","unknown")]
    [InlineData("Display Power: state=OFF","unknown")]
    [InlineData("permission denied","unknown")]
    public void YogaReadsPowerStateWithoutGuessing(string text,string expected)=>Assert.Equal(expected,YogaBook.State(text));

    [Fact]
    public async Task YogaIsOptInAndPersistsOnlyItsBinding()
    {
        using var dir=new Scratch();using var pc=new Storage(dir.Path);
        var cable=new YogaCable();
        var yoga=new YogaBook(pc,cable.Run);Assert.Null(yoga.Bound);
        await yoga.Configure(true);
        Assert.NotNull(yoga.Bound);
        Assert.Equal(32,Storage.Load(Path.Combine(dir.Path,"yoga-book.dat")).Length);
        var loaded=new YogaBook(pc,cable.Run);
        Assert.Equal(yoga.Bound,loaded.Bound);
        Assert.Equal("awake",(await loaded.Inspect(loaded.Bound!,false,()=>true)).State);
        await loaded.Configure(false);
        Assert.Null(new YogaBook(pc,cable.Run).Bound);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>loaded.Inspect(yoga.Bound!,true,()=>true));
        Assert.Equal(0,cable.Writes);
    }

    [Theory]
    [InlineData("wrong-tablet")]
    [InlineData("unplugged")]
    [InlineData("model")]
    [InlineData("multiple")]
    [InlineData("replaced")]
    [InlineData("revoked")]
    [InlineData("paused")]
    [InlineData("usb-off")]
    [InlineData("network")]
    [InlineData("re-linked")]
    public async Task YogaFailsClosedWhenDeviceOrPermissionChanges(string scenario)
    {
        using var dir=new Scratch();using var pc=new Storage(dir.Path);
        var cable=new YogaCable();
        var yoga=new YogaBook(pc,cable.Run);
        await yoga.Configure(true);
        var binding=yoga.Bound!;
        bool allowed=true;
        switch(scenario){
            case "wrong-tablet":cable.Serial="YOGA_TEST_02";break;
            case "unplugged":cable.Offline=true;break;
            case "model":cable.Model="Phone";break;
            case "multiple":cable.Multiple=true;break;
            case "replaced":cable.OnRead=()=>cable.Serial="OTHER_USB";break;
            case "revoked":cable.OnRead=()=>allowed=false;break;
            case "paused":pc.Change(p=>p with{Paused=true});break;
            case "usb-off":pc.Change(p=>p with{Usb=false});break;
            case "network":cable.Serial="192.0.2.2:5555";break;
            case "re-linked":await yoga.Configure(false);await yoga.Configure(true);break;
        }
        var err=await Assert.ThrowsAsync<InvalidOperationException>(()=>yoga.Inspect(binding,true,()=>allowed));
        Assert.DoesNotContain(cable.Serial,err.Message);
        Assert.Equal(0,cable.Writes);
    }
    [Fact]
    public async Task YogaRevocationWinsDuringInitialUsbInspection()
    {
        using var dir=new Scratch();using var pc=new Storage(dir.Path);
        var cable=new YogaCable();
        var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var yoga=new YogaBook(pc,async (args,ct)=>{
            if(args[0]=="devices"){started.TrySetResult();await resume.Task.WaitAsync(ct);}
            return await cable.Run(args,ct);
        });
        var selecting=yoga.Configure(true);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(3));
        await yoga.Configure(false);
        resume.TrySetResult();
        await Assert.ThrowsAsync<InvalidOperationException>(()=>selecting);
        Assert.Null(yoga.Bound);
        Assert.Null(new YogaBook(pc,cable.Run).Bound);
        Assert.Equal(0,cable.Writes);
    }
    [Fact]
    public async Task YogaNeverClaimsSleepIfAndroidStaysAwake()
    {
        using var dir=new Scratch();using var pc=new Storage(dir.Path);
        var cable=new YogaCable{NoEffect=true};
        var yoga=new YogaBook(pc,cable.Run);await yoga.Configure(true);
        var err=await Assert.ThrowsAsync<InvalidOperationException>(()=>yoga.Inspect(yoga.Bound!,true,()=>true));
        Assert.Contains("Chưa xác nhận",err.Message);Assert.Equal(1,cable.Writes);
        cable.State="Uncertain";
        Assert.Equal("unknown",(await yoga.Inspect(yoga.Bound!,true,()=>true)).State);
        Assert.Equal(1,cable.Writes);
    }

    [Theory]
    [InlineData("remote","sleep")]
    [InlineData("wifi","sleep")]
    [InlineData("usb","sleep")]
    [InlineData("remote","asleep")]
    [InlineData("remote","wrong-action")]
    [InlineData("remote","different-rid")]
    [InlineData("remote","rebind")]
    [InlineData("remote","disabled")]
    [InlineData("remote","unregistered")]
    [InlineData("remote","revoke")]
    [InlineData("remote","unplugged")]
    public async Task YogaSignedSleepOnPairedWire(string via,string scenario)
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        using var signer=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pub=Convert.ToBase64String(signer.ExportSubjectPublicKeyInfo());
        var key=InternetProof.NewKey();
        pc.Change(s=>s with{Internet=true,Paired=[new Trust(phone.Key,"Phone",1,Internet:true,InternetKey:key,Provisioned:true,
            Power:scenario!="disabled",PowerKey:scenario=="unregistered"?"":pub)]});
        var cable=new YogaCable{State=scenario=="asleep"?"Asleep":"Awake"};
        var yoga=new YogaBook(pc,cable.Run);await yoga.Configure(true);
        int windowsCalls=0;
        using var engine=new CodexEngine(pc);
        using var host=new LinkServer(pc,engine,new PowerControl(_=>{windowsCalls++;return Task.CompletedTask;}),new Route()){Yoga=yoga};
        using var wire=new Connection();await wire.Open(host,phone,pc,via);
        await wire.Send(new{op="connect",host=host.Id,controls=true,boundInternet=true});
        if(via=="remote"){
            var handshake=await wire.Next("remoteProof");
            await wire.Send(new{op="remoteProof",proof=Proof(key,pc.Key,phone.Key,handshake.Str("nonce"))});
        }
        var controls=await wire.Next("controls");
        const string rid="sleep-1",action=YogaBook.SleepAction;
        Assert.Equal(0,PowerControl.Delay(action));
        await wire.Send(new{op="yogaStatus",rid="read",action="shutdown",serial="ignored",command="ignored"});
        if(scenario is "disabled" or "unregistered"){
            Assert.False(controls.Is("yogaBook"));
            Assert.Equal("read",(await wire.Next("powerError")).Str("rid"));
            await wire.Send(new{op="powerPrepare",rid,action});
            Assert.Equal(rid,(await wire.Next("powerError")).Str("rid"));
            Assert.Equal(0,cable.Writes);return;
        }
        Assert.True(controls.Is("yogaBook"));
        var status=await wire.Next("yogaState");
        Assert.Equal(scenario=="asleep"?"asleep":"awake",status.Str("state"));
        Assert.DoesNotContain(cable.Serial,status.GetRawText());
        Assert.Equal(0,cable.Writes);
        await wire.Send(new{op="powerPrepare",rid,action});
        var challenge=await wire.Next("powerChallenge");
        Assert.Equal(action,challenge.Str("action"));Assert.Equal(rid,challenge.Str("rid"));
        string token=challenge.Str("token");
        var body=PowerProof.Body(pc.Key,phone.Key,scenario=="wrong-action"?"sleep":action,token);
        string signature=Convert.ToBase64String(signer.SignData(body,HashAlgorithmName.SHA256,DSASignatureFormat.Rfc3279DerSequence));
        if(scenario=="rebind"){await yoga.Configure(false);await yoga.Configure(true);}
        if(scenario=="revoke")host.DevicePolicy(phone.Key,"power",false);
        if(scenario=="unplugged")cable.Offline=true;
        var confirm=new{op="powerConfirm",rid=scenario=="different-rid"?"other":rid,action,token,signature,transport="9",code=26};
        await wire.Send(confirm);
        if(scenario is "sleep" or "asleep"){
            var state=await wire.Next("yogaState");Assert.Equal("asleep",state.Str("state"));
            Assert.Equal(scenario=="sleep",state.Is("changed"));
            await wire.Send(confirm);
            Assert.Equal(rid,(await wire.Next("powerError")).Str("rid"));
        }else Assert.NotEmpty((await wire.Next("powerError")).Str("message"));
        Assert.Equal(scenario=="sleep"?1:0,cable.Writes);
        Assert.Equal(0,windowsCalls);Assert.False(host.Power.Waiting);
        await wire.Send(new{op="bye"});await wire.Handler.WaitAsync(TimeSpan.FromSeconds(3));
    }
}
