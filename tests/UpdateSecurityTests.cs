using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UmiLink;

namespace UmiLink.Tests;

public sealed class UpdateSecurityTests
{
    private static object Asset(byte[] bytes)=>new{size=bytes.Length,sha256=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()};
    private static byte[] Signed(ECDsa key,object payload,bool corrupt=false)
    {
        var body=Json.Bytes(payload);
        var signature=key.SignData(body,HashAlgorithmName.SHA256,DSASignatureFormat.Rfc3279DerSequence);
        if(corrupt)body[^1]^=1;
        return Json.Bytes(new{body=Convert.ToBase64String(body),signature=Convert.ToBase64String(signature)});
    }
    [Fact] public void RetireCompletedUpdatesOnlyAfterTheNewHostStartsAndTheInstallerReleasesTheFile()
    {
        var dir=Directory.CreateTempSubdirectory("umi-retire-").FullName;
        var metadata=Path.Combine(dir,"release.json");
        var archive=Path.Combine(dir,"package.zip");
        try{
            using var signer=ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var key=signer.ExportSubjectPublicKeyInfo();
            byte[] bytes=[1,2,3];
            var manifest=new{schema=1,version="1.4.2",code=10402,windows=Asset(bytes),android=Asset(bytes)};
            File.WriteAllBytes(metadata,Signed(signer,manifest));
            File.WriteAllBytes(archive,bytes);
            Assert.False(UpdateInstaller.AlreadyInstalled(dir,key,10401));
            using(var handle=File.OpenRead(archive))
                Assert.False(UpdateInstaller.AlreadyInstalled(dir,key,10402));
            Assert.True(UpdateInstaller.AlreadyInstalled(dir,key,10402));
            Assert.True(UpdateInstaller.AlreadyInstalled(dir,key,10403));
            File.WriteAllBytes(metadata,Signed(signer,manifest,true));
            Assert.False(UpdateInstaller.AlreadyInstalled(dir,key,10402));
            File.WriteAllBytes(metadata,new byte[ReleaseManifest.Limit+1]);
            Assert.False(UpdateInstaller.AlreadyInstalled(dir,key,10402));
        }finally{
            File.Delete(metadata);File.Delete(archive);Directory.Delete(dir);
        }
    }
    [Fact] public void UsbInstallRequiresTheExactApkPairedWithTheWindowsBuild()
    {
        byte[] data=[5,4,3,2,1];string expected=Convert.ToHexString(SHA256.HashData(data));
        using var valid=new MemoryStream(data);
        Assert.True(UsbTools.IsBundledApk(valid,expected));
        using var changed=new MemoryStream([5,4,3,2,0]);
        Assert.False(UsbTools.IsBundledApk(changed,expected));
        Assert.False(UsbTools.IsBundledApk(valid,null));
    }
    [Fact] public void TrustedReleaseKeyIsEmbeddedAndVersionMatchesAssembly()
    {
        using var key=ECDsa.Create();var bytes=ReleaseManifest.PublicKey();
        key.ImportSubjectPublicKeyInfo(bytes,out var n);
        Assert.Equal(bytes.Length,n);Assert.Equal(256,key.KeySize);
        var build=typeof(ReleaseManifest).Assembly.GetName().Version!;
        Assert.Equal(build.Major*10000+build.Minor*100+build.Build,ReleaseManifest.CurrentCode);
        Assert.True(new Prefs().CheckUpdates);
    }
    [Fact] public void WindowsChecksRespectOptOutAndSkipOnlyTheChosenVersion()
    {
        var now=Json.Now;var current=ReleaseManifest.CurrentCode;
        var prefs=new Prefs{SkippedVersion=current+1};
        Assert.False(AppUpdates.Announce(prefs,current));
        Assert.False(AppUpdates.Announce(prefs,current+1));
        Assert.True(AppUpdates.Announce(prefs,current+2));
        Assert.True(AppUpdates.Due(prefs,now,0));
        Assert.False(AppUpdates.Due(prefs with{CheckUpdates=false},now,0));
        Assert.False(AppUpdates.Announce(prefs with{CheckUpdates=false},current+2));
        Assert.Equal(7_200_000L,AppUpdates.Interval);
        Assert.True(AppUpdates.Due(prefs with{LastUpdateCheck=now-1},now,0));
        Assert.False(AppUpdates.Due(prefs,now,now-7_199_999));
        Assert.True(AppUpdates.Due(prefs,now,now-7_200_000));
        Assert.True(AppUpdates.Due(prefs,now,now+1));
        Assert.False(AppUpdates.Due(prefs with{CheckUpdates=false},now,0));
        Assert.False(AppUpdates.Due(prefs,now,now-60_000));
        Assert.True(AppUpdates.Due(prefs with{LastUpdateCheck=now+24*3600*1000L},now,0));
        var legacy=System.Text.Json.JsonSerializer.Deserialize<Prefs>("{\"checkUpdates\":false}",Json.Options)!;
        Assert.False(legacy.CheckUpdates);
    }
    [Fact] public void SignedMetadataAndActualBytesAreBothRequired()
    {
        using var signer=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var key=signer.ExportSubjectPublicKeyInfo();
        byte[] windows=[10,20,30],android=[40,50];
        var data=new {schema=1,version="2.1.8",code=20108,windows=Asset(windows),android=Asset(android)};
        var issued=Signed(signer,data);
        var release=ReleaseManifest.Verify(issued,key);
        Assert.Equal(20108,release.Code);
        Assert.Equal("https://github.com/TDUmii/UmiLink/releases/download/v2.1.8/UmiLink-Windows-x64.zip",release.Download);
        using var good=new MemoryStream(windows);
        release.Windows.Verify(good);Assert.Equal(0,good.Position);
        using var wrong=new MemoryStream([10,20,31]);using var shortFile=new MemoryStream([10,20]);
        Assert.Throws<CryptographicException>(()=>release.Windows.Verify(wrong));
        Assert.Throws<CryptographicException>(()=>release.Windows.Verify(shortFile));
        Assert.Throws<CryptographicException>(()=>ReleaseManifest.Verify(issued));
        Assert.Throws<CryptographicException>(()=>ReleaseManifest.Verify(Signed(signer,data,true),key));
        Assert.Throws<InvalidDataException>(()=>ReleaseManifest.Verify(new byte[8193],key));
        var mismatch=new{schema=1,version="1.4.2",code=10401,windows=Asset(windows),android=Asset(android)};
        Assert.Throws<InvalidDataException>(()=>ReleaseManifest.Verify(Signed(signer,mismatch),key));
        var huge=new{schema=1,version="1.4.2",code=10402,windows=Asset(windows),android=new{size=100_000_000,sha256=new string('a',64)}};
        Assert.Throws<InvalidDataException>(()=>ReleaseManifest.Verify(Signed(signer,huge),key));
    }
    [Theory]
    [InlineData("../bin/1.0")]
    [InlineData("1.01.0")]
    [InlineData("1.100.0")]
    [InlineData("1.2.99+debug")]
    [InlineData("0.1.2")]
    [InlineData("1.4.0\n")]
    public void VersionIsCanonicalAndNeverAnArbitraryPath(string input)=>
        Assert.Throws<InvalidDataException>(()=>ReleaseManifest.Number(input));
    [Theory]
    [InlineData("https://github.com/TDUmii/UmiLink/releases/latest",true)]
    [InlineData("https://release-assets.githubusercontent.com/a?name=download",true)]
    [InlineData("https://github.com.example.org/file",false)]
    [InlineData("https://other@github.com/file",false)]
    [InlineData("http://github.com/file",false)]
    [InlineData("https://github.com:444/file",false)]
    [InlineData("file:///C:/unverified.exe",false)]
    public void TheEntireRedirectChainMustUseReleaseHosts(string url,bool accepted)=>
        Assert.Equal(accepted,AppUpdates.Trusted(new Uri(url)));
    private static MemoryStream Archive(params (string Name,string Text,int Attr)[] entries)
    {
        var stream=new MemoryStream();
        using(var writer=new ZipArchive(stream,ZipArchiveMode.Create,true)){
            foreach(var e in entries){
                var file=writer.CreateEntry(e.Name);file.ExternalAttributes=e.Attr;
                using var output=file.Open();output.Write(Encoding.UTF8.GetBytes(e.Text));
            }
        }
        stream.Position=0;return stream;
    }
    [Theory]
    [InlineData("Umi Link/../outside.txt",0)]
    [InlineData("Umi Link/docs/../UmiLink.exe",0)]
    [InlineData(@"Umi Link\UmiLink.exe",0)]
    [InlineData("Umi Link/other.exe",0)]
    [InlineData("Umi Link/UmiLink.exe:alias",0)]
    [InlineData("Umi Link/docs/preview/windows.png",0x400)]
    [InlineData("Umi Link/README.md",unchecked((int)0xa1ff0000))]
    [InlineData("Umi Link/private.dat",0)]
    [InlineData("Umi Link/umilink.EXE",0)]
    public void StagingRejectsOutsidePathsUnknownFilesLinksOrDuplicates(string entry,int attributes)
    {
        using var scratch=new Scratch();
        using var stream=Archive(("Umi Link/UmiLink.exe","app",0),("Umi Link/UmiLink.apk","apk",0),(entry,"other",attributes));
        using var zip=new ZipArchive(stream,ZipArchiveMode.Read);
        using(var plan=new UpdateInstaller.PreparedFiles(scratch.Path,Guid.NewGuid().ToString("N")))
            Assert.Throws<InvalidDataException>(()=>plan.Stage(zip));
        Assert.Empty(Directory.EnumerateFiles(scratch.Path,"*",SearchOption.AllDirectories));
    }
    [Theory]
    [InlineData("commit")]
    [InlineData("cancel")]
    [InlineData("locked")]
    public void ReplacingAFolderKeepsUnrelatedFilesAndRollsBackPartialWrites(string mode)
    {
        using var scratch=new Scratch();
        var exe=Path.Combine(scratch.Path,"UmiLink.exe");
        var apk=Path.Combine(scratch.Path,"UmiLink.apk");
        var other=Path.Combine(scratch.Path,"notes.md");
        var doc=Path.Combine(scratch.Path,"README.md");
        File.WriteAllText(exe,"old");File.WriteAllText(apk,"old apk");File.WriteAllText(other,"mine");
        using var stream=Archive(("Umi Link/UmiLink.exe","new",0),("Umi Link/UmiLink.apk","new apk",0),("Umi Link/README.md","readme",0));
        using var zip=new ZipArchive(stream,ZipArchiveMode.Read);
        using(var plan=new UpdateInstaller.PreparedFiles(scratch.Path,Guid.NewGuid().ToString("N"))){
            plan.Stage(zip);
            Assert.Equal("old",File.ReadAllText(exe));
            if(mode=="locked"){
                using var handle=File.Open(exe,FileMode.Open,FileAccess.Read,FileShare.None);
                Assert.ThrowsAny<IOException>(plan.Install);
            }else{
                plan.Install();Assert.Equal("new",File.ReadAllText(exe));
                if(mode=="commit")plan.Complete();
            }
        }
        Assert.Equal("mine",File.ReadAllText(other));
        Assert.Equal(mode=="commit"?"new":"old",File.ReadAllText(exe));
        Assert.Equal(mode=="commit"?"new apk":"old apk",File.ReadAllText(apk));
        Assert.Equal(mode=="commit",File.Exists(doc));
        Assert.Empty(Directory.GetFiles(scratch.Path,"*.umi-*"));
    }
}
