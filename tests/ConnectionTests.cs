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
}
