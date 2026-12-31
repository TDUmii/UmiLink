using System.Net;
using UmiLink;

namespace UmiLink.Tests;

public sealed partial class PairAndRemoteTests
{
    [Fact]
    public void MusicIsLocalOnlyOnTheSameAdapterOrDirectUsb()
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

    [Fact]
    public void OldPreferencesKeepThePairAndOnlyLiveSuspensions()
    {
        using var home=new Scratch();
        using(var first=new Storage(home.Path)){
            var old=new{paired=new[]{new{kid="legacy",name="Device",added=123,power=true,terminal=true,screen=true,held=67}}};
            Storage.Save(Path.Combine(home.Path,"prefs.dat"),Json.Bytes(old));
        }
        using var pc=new Storage(home.Path);
        var phone=Assert.Single(pc.Current.Paired);
        Assert.True(phone.Power);Assert.Equal("legacy",phone.Kid);
        Assert.Equal(1,phone.Held);Assert.Equal("desktopChat",Assert.Single(DeviceAccess.Held(phone)));
    }

    [Theory]
    [InlineData("screen")]
    [InlineData("terminal")]
    public void ObsoleteGrantsCannotBeRequestedOrResumed(string key)
    {
        var d=JsonSerializer.Deserialize<Trust>("""{"kid":"demo","name":"old","terminal":true,"screen":true,"held":67,"power":true}""",Json.Options)!;
        Assert.True(d.Power);
        Assert.Equal("desktopChat",Assert.Single(DeviceAccess.Held(d)));
        Assert.DoesNotContain(key,DeviceAccess.Keys);
        Assert.False(JsonSerializer.SerializeToElement(d,Json.Options).TryGetProperty(key,out _));
        Assert.Throws<InvalidOperationException>(()=>DeviceAccess.Set(d,key,true));
        Assert.Throws<InvalidOperationException>(()=>DeviceAccess.Check(d,key,"resume","usb",true));
    }
    [Theory]
    [InlineData("usb")]
    [InlineData("remote")]
    public async Task OldClientsCanSyncButCannotRestoreRetiredControls(string via)
    {
        using var a=new Scratch();using var b=new Scratch();using var pc=new Storage(a.Path);using var phone=new Storage(b.Path);
        var key=InternetProof.NewKey();
        pc.Change(s=>s with{Internet=true,Paired=[new Trust(phone.Key,"Phone",1,Internet:true,InternetKey:key,Provisioned:true,DesktopChat:true,Held:66)]});
        using var engine=new CodexEngine(pc);using var server=new LinkServer(pc,engine,transport:new Route());
        using var wire=new Connection();await wire.Open(server,phone,pc,via);
        await wire.Send(new{op="connect",host=server.Id,controls=true,boundInternet=true,monitor=true,terminal=true,screen=true});
        if(via=="remote"){
            var challenge=await wire.Next("remoteProof");
            await wire.Send(new{op="remoteProof",proof=Proof(key,pc.Key,phone.Key,challenge.Str("nonce"))});
        }
        var c=await wire.Next("controls");
        Assert.True(c.Is("desktopChat"));
        Assert.False(c.TryGetProperty("terminal",out _));
        Assert.False(c.Get("monitor").TryGetProperty("screen",out _));
        Assert.Empty(c.Get("access").Values("held"));
        foreach(var retired in new[]{"terminal","screen"}){
            await wire.Send(new{op="accessChange",action="request",key=retired,revision=c.Get("access").Str("revision"),rid=Guid.NewGuid()});
            Assert.Equal("accessChange",(await wire.Next("error")).Str("op"));
            Assert.Null(server.AccessRequest);
        }
        await wire.Send(new{op="sync"});
        Assert.True((await wire.Next("controls")).Is("desktopChat"));
    }
}
