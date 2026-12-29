using UmiLink;
namespace UmiLink.Tests;
public sealed class ModesAndActivityTests
{
    private static JsonElement El(object o)=>JsonSerializer.SerializeToElement(o,Json.Options);
    private static JsonElement Models()=>El(new {data=new object[]{
        new {id="a",isDefault=true,displayName="A",defaultReasoningEffort="low",supportedReasoningEfforts=new[]{new{reasoningEffort="low"},new{reasoningEffort="persistent"},new{reasoningEffort="max"}},serviceTiers=new[]{new{id="priority"}}},
        new {id="b",displayName="B",defaultReasoningEffort="high",supportedReasoningEfforts=new[]{new{reasoningEffort="high"}},additionalSpeedTiers=new[]{"fast","ultrafast","not-a-tier"}},
        new {id="c",displayName="Other",hidden=true}
    }});
    [Fact]
    public void CatalogReadsModelSpecificModesAndNoOtherSettings()
    {
        var models=ModelOptions.Read(Models(),El(new{model="a",model_reasoning_effort="max",service_tier="fast",private_key="NEVER_SEND"}));
        Assert.Equal(2,models.Length); Assert.Equal("max",models[0].Effort);
        Assert.Equal("priority",models[0].Tier);Assert.Contains("persistent",models[0].Efforts);
        Assert.Equal(new[]{"priority","ultrafast"},models[1].Tiers);
        Assert.DoesNotContain("NEVER_SEND",JsonSerializer.Serialize(models));
        var restricted=ModelOptions.Read(Models(),El(new{model="b",features=new{fast_mode=false}}));
        Assert.True(restricted[1].Default);Assert.False(restricted[0].Default);
        Assert.All(restricted,m=>Assert.Empty(m.Tiers));
    }
    [Fact]
    public void ReasoningAndFastApplyToBothNewThreadAndNextTurn()
    {
        var a=ModelOptions.Read(Models(),default)[0];
        var choice=a.Resolve(El(new{effort="persistent",serviceTier="priority"}));
        var start=new Dictionary<string,object?>(); var turn=new Dictionary<string,object?>();
        a.Apply(start,choice.Effort,choice.Tier,false);a.Apply(turn,choice.Effort,choice.Tier,true);
        Assert.Equal("persistent",El(start).Get("config").Str("model_reasoning_effort"));
        Assert.Equal("priority",start["serviceTier"]);Assert.Equal("persistent",turn["effort"]);Assert.Equal("priority",turn["serviceTier"]);
        var next=a.Resolve(El(new{effort="low",serviceTier="default"}));a.Apply(turn,next.Effort,next.Tier,true);
        Assert.Equal("default",turn["serviceTier"]);Assert.Equal("low",turn["effort"]);
    }
    [Fact]
    public void UnsupportedLevelsAreRejectedBeforeSending()
    {
        var models=ModelOptions.Read(Models(),default);
        Assert.Throws<InvalidOperationException>(()=>models[1].Resolve(El(new{effort="persistent"})));
        Assert.Throws<InvalidOperationException>(()=>models[0].Resolve(El(new{serviceTier="ultrafast"})));
        Assert.Throws<InvalidOperationException>(()=>models[0].Resolve(El(new{serviceTier="nonsense"})));
    }
    [Fact]
    public void AllCommandsSurviveMultipleHistoryPagesWithoutOutputInTheList()
    {
        var items=Enumerable.Range(0,241).Select(i=>new {type="commandExecution",id="c"+i,
          command="pwsh.exe -Command \"rtk git status\"",status="completed",durationMs=234,exitCode=0,aggregatedOutput="ON_DEMAND_ONLY",startedAtMs=3400+i});
        var result=El(new{data=new[]{new{items}},nextCursor="next"});
        var page=CodexEngine.History(result,"prev","");
        var rows=page.Rows.ToList();
        while(page.Cursor.StartsWith("umi.",StringComparison.Ordinal))
        {
            var (source,anchor)=CodexEngine.HistoryCursor(page.Cursor);
            page=CodexEngine.History(result,source,anchor);rows.InsertRange(0,page.Rows);
        }
        Assert.Equal("next",page.Cursor);Assert.Equal(241,rows.Count);
        Assert.Equal(Enumerable.Range(0,241).Select(i=>"c"+i),rows.Select(r=>r.Id));
        Assert.All(rows,r=>{Assert.Equal("git status",r.Label);Assert.Equal(234,r.DurationMs);Assert.Equal(0,r.ExitCode);Assert.Equal("prev",r.Source);});
        Assert.DoesNotContain("ON_DEMAND_ONLY",JsonSerializer.Serialize(rows));
    }
    [Fact]
    public void CommandDetailKeepsExitCodeAndRedactsCommonSecrets()
    {
        const string sampleLabel="PRIVATE KEY";
        var item=El(new {type="commandExecution",command="tool --password 'DONT_PRINT' --token SECRET_VALUE",aggregatedOutput=
            $"OK \u001b[31mwarn\u001b[0m\nAuthorization: Bearer no_such_value\nAPI_KEY=\"PRIVATE_VALUE\"\n-----BEGIN {sampleLabel}-----\nKEY_BODY\n-----END {sampleLabel}-----\n",
            status="failed",durationMs=1410,exitCode=3,cwd=@"C:\Demo"});
        var detail=ActivityView.Describe(item);var result=JsonSerializer.Serialize(detail);
        foreach(var s in new[]{"DONT_PRINT","SECRET_VALUE","no_such_value","PRIVATE_VALUE","KEY_BODY","[31m"})Assert.DoesNotContain(s,result);
        Assert.Contains("warn",detail.Output);Assert.Equal(1410,detail.DurationMs);Assert.Equal(3,detail.ExitCode);
        Assert.Throws<InvalidOperationException>(()=>ActivityView.Describe(El(new{type="reasoning"})));
    }
    [Fact]
    public void DetailLimitsAndUnicodeAreSafeAndMissingExitCodeStaysUnknown()
    {
        var item=El(new{type="commandExecution",command="Get-Date",aggregatedOutput="begin"+string.Concat(Enumerable.Repeat("🧰",41000))+"end",status="inProgress"});
        var detail=ActivityView.Describe(item);
        Assert.True(detail.Cut);Assert.True(detail.Output.Length<48200);
        Assert.StartsWith("begin",detail.Output);Assert.EndsWith("end",detail.Output);
        Assert.Null(detail.ExitCode);Assert.Null(detail.DurationMs);
        Assert.DoesNotContain('\uFFFD',El(detail).Str("output",100000));
    }
    [Fact]
    public void StampIsOnlyForLocalSessionFileAndChangesOnAdditionalActivity()
    {
        using var dir=new Scratch();
        var id=Guid.NewGuid().ToString();
        var path=Path.Combine(dir.Path,"sessions","rollout-"+id+".jsonl");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path,"a");
        Assert.Equal(path,ActivityView.SessionFile(dir.Path,id,path));
        Assert.Null(ActivityView.SessionFile(dir.Path,id,Path.Combine(dir.Path,"other",id+".jsonl")));
        Assert.Null(ActivityView.SessionFile(dir.Path,Guid.NewGuid().ToString(),path));
        Assert.Null(ActivityView.SessionFile(dir.Path,id,Path.Combine(dir.Path,"sessions","..","x",id+".jsonl")));
        var before=ActivityView.Stamp(path);File.AppendAllText(path,"Z");Assert.NotEqual(before,ActivityView.Stamp(path));
    }
}
