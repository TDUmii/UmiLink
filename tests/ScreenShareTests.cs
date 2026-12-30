using System.Drawing;
using System.Net;
using UmiLink;

namespace UmiLink.Tests;

public sealed partial class PairAndRemoteTests
{
    private sealed class TestSurface:IScreenSurface
    {
        public bool Interactive{get;set;}=true;
        public ScreenArea[] Displays=[new("Main",new(0,0,1920,1080)),new("Left",new(-1600,-120,1600,900))];
        public ScreenArea[] Areas()=>Displays;
        public int Captures;
        public Action? OnCapture;
        public readonly List<ScreenGesture> Inputs=[];
        public ScreenFrame Capture(ScreenArea area,bool detail)
        {
            Interlocked.Increment(ref Captures);OnCapture?.Invoke();
            var size=WindowsSurface.SizeFor(area.Bounds.Size,detail);
            using var b=new Bitmap(size.Width,size.Height);
            using(var g=Graphics.FromImage(b)){g.Clear(Color.SlateBlue);}
            return new(WindowsSurface.Encode(b,detail),b.Width,b.Height,4600,6000);
        }
        public bool Apply(ScreenGesture g){Inputs.Add(g);return true;}
    }
    private sealed class Banner:IDisposable
    {
        public volatile bool Closed;
        public void Dispose()=>Closed=true;
    }
    private sealed class ScreenTest:IDisposable
    {
        private readonly Scratch a=new(),b=new();
        internal readonly Storage Pc,Phone;
        private readonly CodexEngine engine;
        internal readonly LinkServer Server;
        internal readonly TestSurface Surface=new();
        internal readonly Connection Wire=new();
        internal readonly Banner Status=new();
        internal LinkServer.ScreenNotice? Notice;
        private readonly string key=InternetProof.NewKey();
        internal string Scope="",Lease="",Token="";
        internal Guid Rid=Guid.NewGuid();
        internal long Now=100_000;
        public ScreenTest(bool grant=true)
        {
            Pc=new(a.Path);Phone=new(b.Path);
            Pc.Change(s=>s with{Internet=true,ShareMonitor=false,Paired=[new Trust(Phone.Key,"Demo",1,Internet:true,InternetKey:key,Provisioned:true,
                DesktopChat:true,Terminal:true,Audio:true,Screenshot:true,Screen:grant)]});
            engine=new(Pc);Server=new(Pc,engine,transport:new Route()){Surface=Surface,ScreenClock=()=>Interlocked.Read(ref Now),
                ShowScreenNotice=n=>{Notice=n;return Task.FromResult<IDisposable?>(Status);}};
        }
        internal async Task<JsonElement> Open(string via="usb",bool support=true)
        {
            await Wire.Open(Server,Phone,Pc,via);
            await Wire.Send(new{op="connect",host=Server.Id,controls=true,boundInternet=true,monitor=true,screen=support});
            if(via=="remote"){
                var challenge=await Wire.Next("remoteProof");
                await Wire.Send(new{op="remoteProof",proof=Proof(key,Pc.Key,Phone.Key,challenge.Str("nonce"))});
            }
            var c=await Wire.Next("controls");Scope=c.Get("monitor").Str("scope");return c;
        }
        internal Task Start(bool control=false,int index=0)=>Wire.Send(new{op="screenStart",scope=Scope,rid=Rid,control,index});
        internal async Task<JsonElement> Ready(bool control=false,int index=0)
        {
            await Start(control,index);var ready=await Wire.Next("screenReady");Lease=ready.Str("lease");
            Assert.Equal(24,Lease.Length);Assert.Equal(Rid.ToString(),ready.Str("rid"));Assert.Equal(control,ready.Is("control"));
            return ready;
        }
        internal Task Request(int after=0,bool detail=false)=>Wire.Send(new{op="screenPull",scope=Scope,rid=Rid,lease=Lease,after,detail});
        internal async Task<JsonElement> Pull(int after=0,bool detail=false)
        {
            await Request(after,detail);var frame=await Wire.Next("screenFrame");Token=frame.Str("token");
            Assert.Equal(after+1,frame.Num("number"));Assert.Equal(24,Token.Length);return frame;
        }
        internal Task Tap(int seq,string? token=null,string? lease=null)=>Wire.Send(new{op="screenInput",scope=Scope,rid=Rid,lease=lease??Lease,
            seq,token=token??Token,action="click",x=10000,y=0});
        public void Dispose(){Wire.Dispose();Server.Dispose();engine.Dispose();Pc.Dispose();Phone.Dispose();a.Dispose();b.Dispose();}
    }
    [Fact]
    public void ScreenIsOnlyOfferedOverTheSameAdapterOrDirectUsb()
    {
        Assert.True(LinkServer.LocalRoute("wifi",Local.Ip,PhoneIp,[Local]));
        Assert.False(LinkServer.LocalRoute("wifi",IPAddress.Loopback,PhoneIp,[Local]));
        Assert.False(LinkServer.LocalRoute("wifi",Local.Ip,IPAddress.Parse("192.168.51.7"),[Local]));
        Assert.False(LinkServer.LocalRoute("wifi",Local.Ip,Local.Broadcast,[Local]));
        Assert.False(LinkServer.LocalRoute("remote",Local.Ip,PhoneIp,[Local]));
        Assert.False(LinkServer.LocalRoute("remote",IPAddress.Loopback,IPAddress.Loopback,[]));
        Assert.False(LinkServer.LocalRoute("usb",Local.Ip,PhoneIp,[Local]));
        Assert.True(LinkServer.LocalRoute("usb",IPAddress.Loopback,IPAddress.Loopback,[]));
    }
    [Theory]
    [InlineData("usb",false,true)]
    [InlineData("usb",true,false)]
    [InlineData("remote",true,true)]
    [InlineData("wifi",true,true)] // a loopback connection claiming Wi-Fi is not on the LAN
    public async Task ExistingGrantsRemoteAndLegacyClientsDoNotConferScreenAccess(string via,bool grant,bool support)
    {
        using var h=new ScreenTest(grant);
        var c=await h.Open(via,support);
        Assert.Equal(support&&via=="usb",c.Get("monitor").Is("screenLocal"));
        Assert.Equal(support&&grant,c.Get("access").Values("enabled").Any(k=>k.GetString()=="screen"));
        await h.Start(true);Assert.Contains("quyền",(await h.Wire.Next("screenEnded")).Str("message"));
        Assert.Null(h.Notice);Assert.Equal(0,h.Surface.Captures);Assert.Empty(h.Surface.Inputs);
    }
    [Fact]
    public async Task NewScreenPermissionCanOnlyBeIssuedByWindowsAndStopsOnRevocation()
    {
        using var h=new ScreenTest(false);var c=await h.Open();
        Assert.False(c.Get("monitor").Is("screen"));
        await h.Wire.Send(new{op="accessChange",revision=c.Get("access").Str("revision"),rid=Guid.NewGuid(),key="screen",action="request"});
        var pending=(await h.Wire.Next("controls")).Get("access");
        Assert.Equal("screen",pending.Str("waiting"));Assert.False(pending.TryGetProperty("ticket",out _));
        h.Server.DecideAccess(JsonSerializer.SerializeToElement(h.Server.AccessRequest,Json.Options).Str("ticket"),true);
        Assert.True((await h.Wire.Next("controls")).Get("monitor").Is("screen"));
        await h.Ready(true);await h.Pull();
        h.Server.DevicePolicy(h.Phone.Key,"screen",false);
        Assert.True(h.Status.Closed);Assert.False(h.Server.SharingScreen);
        await h.Wire.Next("screenEnded");await h.Tap(1);await h.Start(true);await h.Wire.Next("screenEnded");
        Assert.Empty(h.Surface.Inputs);Assert.True(h.Pc.Current.Paired[0].Screenshot);
    }
    [Fact]
    public async Task ViewerRequiresVisibleIndicatorAndAckAndStaticFramesCarryNoSecondJpeg()
    {
        using var h=new ScreenTest();
        await h.Open();var ready=await h.Ready();
        Assert.Equal(2,ready.Num("count"));Assert.False(h.Notice!.Control);
        Assert.Equal(0,h.Surface.Captures);Assert.True(h.Server.SharingScreen);
        var first=await h.Pull();Assert.False(first.Is("same"));Assert.Equal(960,first.Num("width"));
        using var b=new MemoryStream(first.Get("jpeg").GetBytesFromBase64());
        using var image=Image.FromStream(b);Assert.Equal(960,image.Width);Assert.Equal(540,image.Height);
        Assert.DoesNotContain("Main",first.GetRawText());Assert.DoesNotContain("path",first.GetRawText());
        await h.Tap(1);
        Assert.Contains("chỉ xem",(await h.Wire.Next("screenAck")).Str("message"));Assert.Empty(h.Surface.Inputs);
        h.Now+=300;await h.Request(0);var second=await h.Pull(1);
        Assert.Equal(2,h.Surface.Captures);Assert.True(second.Is("same"));Assert.Equal(JsonValueKind.Null,second.Get("jpeg").ValueKind);
        h.Now+=450;var detail=await h.Pull(2,true);Assert.False(detail.Is("same"));Assert.Equal(1440,detail.Num("width"));
        h.Notice.Stop();await h.Wire.Next("screenEnded");Assert.True(h.Status.Closed);Assert.False(h.Server.SharingScreen);
    }
    [Fact]
    public async Task ControlIsScopedToTheActualDisplayWireAndFreshFrameWithNoInputReplay()
    {
        using var h=new ScreenTest();await h.Open();var ready=await h.Ready(true,1);
        Assert.Equal(1600,ready.Num("width"));await h.Pull();
        await h.Tap(1,lease:Json.Id());await h.Tap(2,Json.Id());
        Assert.Contains("cập nhật",(await h.Wire.Next("screenAck")).Str("message"));Assert.Empty(h.Surface.Inputs);
        await h.Tap(3);Assert.Equal("",(await h.Wire.Next("screenAck")).Str("message"));
        Assert.Equal(new Point(-1,-120),Assert.Single(h.Surface.Inputs).Start);
        h.Now+=200;await h.Tap(3);await h.Tap(4);
        Assert.Equal(4,(await h.Wire.Next("screenAck")).Num("seq"));Assert.Equal(2,h.Surface.Inputs.Count);
        h.Now+=2501;await h.Tap(5);
        Assert.Contains("cập nhật",(await h.Wire.Next("screenAck")).Str("message"));
        Assert.Equal(2,h.Surface.Inputs.Count);await h.Pull(1);
        h.Surface.Displays=[new("Other",new(0,0,1920,1080))];await h.Tap(6);await h.Wire.Next("screenEnded");
        Assert.Equal(2,h.Surface.Inputs.Count);Assert.True(h.Status.Closed);
    }
    [Fact]
    public async Task NoFrameOrInputAfterAccessChangesDuringCapture()
    {
        using var h=new ScreenTest();await h.Open();await h.Ready(true);
        h.Surface.OnCapture=()=>h.Server.DevicePolicy(h.Phone.Key,"screen",false);
        await h.Request();
        string kind;
        do{kind=(await h.Wire.Next()).Str("kind");}while(!kind.StartsWith("screen",StringComparison.Ordinal));
        Assert.Equal("screenEnded",kind);
        await h.Start(true);
        do{kind=(await h.Wire.Next()).Str("kind");}while(!kind.StartsWith("screen",StringComparison.Ordinal));
        Assert.Equal("screenEnded",kind);
        Assert.True(h.Status.Closed);Assert.False(h.Server.SharingScreen);
    }
    [Theory]
    [InlineData("background")]
    [InlineData("locked")]
    [InlineData("idle")]
    [InlineData("disconnect")]
    [InlineData("paused")]
    [InlineData("replaced")]
    public async Task BothEndsAndInactivityTerminateTheSession(string reason)
    {
        using var h=new ScreenTest();await h.Open();await h.Ready(true);
        switch(reason){
            case "background":await h.Wire.Send(new{op="screenStop",scope=h.Scope,rid=h.Rid});break;
            case "locked":h.Surface.Interactive=false;break;
            case "idle":h.Now+=7501;break;
            case "disconnect":h.Wire.Tls.Dispose();break;
            case "paused":h.Pc.Change(s=>s with{Paused=true});h.Server.SettingsChanged();break;
            case "replaced":
                using(var other=new Connection()){
                    await other.Open(h.Server,h.Phone,h.Pc);await other.Send(new{op="connect",host=h.Server.Id,controls=true,monitor=true,screen=true});
                    await other.Next("controls");
                }
                break;
        }
        for(int i=0;i<75&&!h.Status.Closed;i++)await Task.Delay(30);
        Assert.True(h.Status.Closed);Assert.False(h.Server.SharingScreen);Assert.Empty(h.Surface.Inputs);
    }
    [Fact]
    public async Task NoCaptureIfTheLocalIndicatorCannotBeShown()
    {
        using var h=new ScreenTest();h.Server.ShowScreenNotice=_=>Task.FromResult<IDisposable?>(null);
        await h.Open();await h.Start(true);await h.Wire.Next("screenEnded");
        Assert.False(h.Server.SharingScreen);Assert.Equal(0,h.Surface.Captures);
    }
    [Fact]
    public void MouseCoordinatesKeyboardAndJpegBudgetsStayBounded()
    {
        ScreenGesture? Parse(object v)=>ScreenGesture.Parse(JsonSerializer.SerializeToElement(v,Json.Options),new(-1000,-9,1001,101));
        Assert.Equal(new Point(-500,41),Parse(new{action="click",x=5000,y=5000})!.Start);
        Assert.Equal(new Point(0,91),Parse(new{action="drag",x=0,y=0,toX=10000,toY=10000})!.End);
        Assert.NotNull(Parse(new{action="right",x=42,y=20}));Assert.NotNull(Parse(new{action="scroll",x=4,y=8,steps=-3}));
        Assert.Null(Parse(new{action="scroll",x=4,y=8,steps=7}));Assert.Null(Parse(new{action="click",x=5}));
        Assert.Null(Parse(new{action="click",x=-1,y=0}));Assert.Null(Parse(new{action="click",x=4.2,y=50}));
        Assert.Null(Parse(new{action="click",x=0,y=10001}));Assert.Null(Parse(new{action="down",x=0,y=0}));
        Assert.Null(Parse(new{action="key",key="Win"}));Assert.Null(Parse(new{action="key",key="Ctrl+R"}));
        Assert.Null(Parse(new{action="text",text="a\nb"}));Assert.Null(Parse(new{action="text",text=new string('a',161)}));
        Assert.Equal("tiếng Việt",Parse(new{action="text",text="tiếng Việt"})!.Text);
        Assert.Equal(13,Parse(new{action="key",key="Enter"})!.Key);
        foreach(int width in new[]{1920,2560,3840,5760})foreach(int x in new[]{0,1,width/2,width-1})
            Assert.Equal(x,WindowsSurface.Absolute(x,width)*width/65536);
        Assert.Equal(new Size(540,960),WindowsSurface.SizeFor(new Size(1080,1920),false));
        Assert.Equal(new Size(900,600),WindowsSurface.SizeFor(new Size(900,600),true));
        Assert.Equal(new Size(1440,810),WindowsSurface.SizeFor(new Size(3840,2160),true));
    }
}
