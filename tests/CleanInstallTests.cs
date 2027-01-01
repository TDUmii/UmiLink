using UmiLink;

namespace UmiLink.Tests;

public sealed partial class PairAndRemoteTests
{
    private static void CheckFreshProfile(Storage pc)
    {
        var prefs=pc.Current;
        Assert.Empty(prefs.Paired);
        Assert.Empty(prefs.Own);
        Assert.Empty(prefs.FixedHost);
        Assert.False(prefs.Internet||prefs.Library||prefs.DesktopFirst||RemoteGateway.ShouldRun(prefs));
        Assert.True(prefs.Locate&&prefs.Lan&&prefs.Usb);
        var folder=Assert.Single(prefs.Folders);
        Assert.Equal(Path.Combine(pc.Dir,"Workspace"),folder.Path);
        Assert.False(folder.Write);
        Assert.Empty(Directory.EnumerateFileSystemEntries(folder.Path));
        Assert.False(File.Exists(TunnelProcess.PathFor(pc.Dir)));
        Assert.False(File.Exists(Path.Combine(pc.Dir,"scheduled-messages.dat")));
        Assert.False(File.Exists(Path.Combine(pc.Dir,"yoga-book.dat")));
    }

    [Fact]
    public async Task NewProfilesPairLocallyBeforeRemoteAccessAndKeepSeparateIdentities()
    {
        using var a=new Scratch();using var b=new Scratch();using var c=new Scratch();
        using var phone=new Storage(c.Path);
        using var other=new Storage(Path.Combine(b.Path,"Hồ sơ khác"));
        CheckFreshProfile(other);
        string pcKey,folderId,key;
        var home=Path.Combine(a.Path,"Máy tính mới");
        using(var pc=new Storage(home)){
            CheckFreshProfile(pc);
            pcKey=pc.Key;folderId=pc.Current.Folders.Single().Id;
            Assert.NotEqual(other.Key,pcKey);
            Assert.NotEqual(other.Current.Folders.Single().Id,folderId);
            using var engine=new CodexEngine(pc);
            using var server=new LinkServer(pc,engine,transport:new Route());
            Assert.Throws<InvalidOperationException>(()=>server.SetupInternet(phone.Key,[]));
            server.Permit(true);
            using var wire=new Connection();
            await wire.Open(server,phone,pc);
            await wire.Send(new{op="connect",host=server.Id,name="Android",pairAck=true,controls=true,boundInternet=true});
            Assert.Equal("verify",(await wire.Next()).Str("kind"));
            var prompt=JsonSerializer.SerializeToElement(server.Info(),Json.Options).Get("request");
            var check=Json.CheckCode(pc.Key,phone.Key);
            Assert.Equal(check,prompt.Str("code"));
            server.Confirm(prompt.Str("ticket"),true);
            await wire.Send(new{op="pairAck",code=check});
            Assert.Equal("usb",(await wire.Next("welcome")).Str("via"));
            Assert.False((await wire.Next("routeConfig")).Is("enabled"));
            Assert.False(RemoteGateway.ShouldRun(pc.Current));
            server.SetupInternet(phone.Key,[]);
            var route=await wire.Next("routeConfig");
            Assert.True(route.Is("enabled")&&route.Is("receipt"));
            Assert.True(RouteDirectory.Valid(route.Str("locator")));
            key=route.Str("internetKey");
            Assert.True(InternetProof.ValidKey(key));
            Assert.False(RemoteGateway.ShouldRun(pc.Current));
            string nonce=InternetProof.NewKey();
            await wire.Send(new{op="routeSaved",nonce,proof=Proof(key,pc.Key,phone.Key,nonce)});
            await wire.Send(new{op="sync"});
            Assert.False((await wire.Next("routeConfig")).Is("receipt"));
            Assert.True(RemoteGateway.ShouldRun(pc.Current));
            var grant=Assert.Single(pc.Current.Paired);
            Assert.False(grant.Power||grant.Audio||grant.Screenshot||grant.DesktopChat);
        }
        using var reopened=new Storage(home);
        Assert.Equal(pcKey,reopened.Key);
        Assert.Equal(folderId,reopened.Current.Folders.Single().Id);
        Assert.True(RemoteGateway.ShouldRun(reopened.Current));
        CheckFreshProfile(other);
        using var secondEngine=new CodexEngine(other);
        using var unrelated=new LinkServer(other,secondEngine,transport:new Route());
        Assert.Throws<InvalidOperationException>(()=>unrelated.SetupInternet(phone.Key,[]));
        using var running=new CodexEngine(reopened);
        using var remote=new LinkServer(reopened,running,transport:new Route());
        using var away=new Connection();
        await away.Open(remote,phone,reopened,"remote");
        await away.Send(new{op="connect",host=remote.Id,controls=true,boundInternet=true});
        var challenge=await away.Next("remoteProof");
        await away.Send(new{op="remoteProof",proof=Proof(key,pcKey,phone.Key,challenge.Str("nonce"))});
        Assert.Equal("remote",(await away.Next("welcome")).Str("via"));
        Assert.False(unrelated.Online);
        Assert.Empty(other.Current.Paired);
        remote.DevicePolicy(phone.Key,"internet",false);
        await away.Handler.WaitAsync(TimeSpan.FromSeconds(4));
        Assert.False(remote.Online||RemoteGateway.ShouldRun(reopened.Current));
        var revoked=Assert.Single(reopened.Current.Paired);
        Assert.Empty(revoked.InternetKey);Assert.Empty(revoked.Rendezvous);
        Assert.False(revoked.Provisioned);
    }
}
