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
    [Theory]
    [InlineData("6.3 Astra \u00a0 Persistent","gpt-6.3-astra",true)]
    [InlineData("GPT-6.2 Sol Cao","gpt-6.2-sol",true)]
    [InlineData("6.3 Astra Persistent","gpt-6.3-sol",false)]
    [InlineData("6.3 Astra Persistent","gpt-6",false)]
    [InlineData("6.3 Astra","gpt-6.3-astra",false)]
    [InlineData("6.3 Astra Persistent","user",false)]
    public void NativeSelectorRequiresTheModelAndItsOwnSuffix(string name,string model,bool expected)
        =>Assert.Equal(expected,DesktopModes.ModelLabel(name,model));
    [Fact]
    public void NativeIndexMustMatchTheAdvertisedScaleAndSelectedModel()
    {
        string id="gpt-6.3-astra";
        var levels=DesktopModes.Levels(["persistent","high","low","medium","xhigh","max","ultra"]);
        Assert.Equal(new[]{"low","medium","high","xhigh","max","ultra","persistent"},levels);
        Assert.Equal(6,DesktopModes.Position("6.3 Astra Persistent, 7 trên 7.",id,levels));
        Assert.Equal(2,DesktopModes.Position("GPT-6.3 Astra High, 3 of 7.",id,levels));
        Assert.Equal(-1,DesktopModes.Position("6.3 Astra Cao, 3 trên 5.",id,levels));
        Assert.Equal(-1,DesktopModes.Position("6.2 Sol Cao, 3 trên 7.",id,levels));
        Assert.Equal(-1,DesktopModes.Position("6.3 Astra Cao, 8 trên 7.",id,levels));
        Assert.Empty(DesktopModes.Levels(["high","unexpected"]));
        Assert.True(DesktopModes.RadioLabel("6.3 Astra",id));
        Assert.False(DesktopModes.RadioLabel("6.3 Astra Extended",id));
        Assert.False(DesktopModes.RadioLabel("Mặc định Bộ mô hình khuyên dùng",id));
        Assert.False(DesktopModes.RadioLabel("6.3 Astra","gpt-6.2-astra"));
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LiveUpdatesAreScopedToManagedStartsAndResumes(bool resume)
    {
        const string feature="features.step_model_switching";
        var model=ModelOptions.Read(Models(),default)[0];
        var folder=new Folder("workspace","Folder","example",false);
        var managed=CodexEngine.BasicThreadParameters(folder,resume?"original-thread":"",model,"low","default");
        var config=El(managed).Get("config");
        Assert.True(config.Is(feature));
        Assert.True(config.Is("features.default_mode_request_user_input"));
        Assert.Equal("low",config.Str("model_reasoning_effort"));
        Assert.Equal("read-only",managed["sandbox"]);
        Assert.Equal("on-request",managed["approvalPolicy"]);
        Assert.Equal("user",managed["approvalsReviewer"]);
        Assert.Equal(resume,El(managed).Is("excludeTurns"));
        Assert.Equal(resume?"original-thread":"",El(managed).Str("threadId"));
        Assert.False(managed.ContainsKey(feature));
        var seed=new Dictionary<string,object?>();
        model.Apply(seed,"low","default",turn:false);
        Assert.False(El(seed).Get("config").TryGetProperty(feature,out _));
        var turn=new Dictionary<string,object?>();
        model.Apply(turn,"low","default",turn:true);
        Assert.False(turn.ContainsKey("config"));
    }
    [Fact]
    public void MidTurnModeChangeTargetsOnlyTheExpectedTurnAndRequestedFields()
    {
        var model=ModelOptions.Read(Models(),default)[0];
        var input=El(new{model="a",expectedTurnId="turn-a",effort="persistent",serviceTier="priority",changeSpeed=true,approvalPolicy="never",cwd="elsewhere"});
        var speed=CodexEngine.TurnModeParameters("thread-a","turn-a",model,input);
        Assert.Equal(3,speed.Count);
        Assert.Equal("thread-a",speed["threadId"]);Assert.Equal("turn-a",speed["turnId"]);Assert.Equal("priority",speed["serviceTier"]);
        Assert.Throws<InvalidOperationException>(()=>CodexEngine.TurnModeParameters("thread-a","turn-b",model,input));
        var next=CodexEngine.TurnModeParameters("thread-a","turn-a",model,El(new{model="a",expectedTurnId="turn-a",changeModel=true,effort="persistent",serviceTier="default"}));
        Assert.Equal(5,next.Count);Assert.Equal("a",next["model"]);Assert.Equal("persistent",next["effort"]);Assert.Equal("default",next["serviceTier"]);
        Assert.Throws<InvalidOperationException>(()=>CodexEngine.TurnModeParameters("thread-a","turn-a",model,El(new{model="a",expectedTurnId="turn-a",changeModel=true,effort="unknown"})));
        Assert.Throws<InvalidOperationException>(()=>CodexEngine.TurnModeParameters("thread-a","turn-a",model,El(new{model="a",expectedTurnId="turn-a",changeSpeed=true,serviceTier="bogus"})));
    }
    [Fact]
    public void BackgroundNeverOpensThePairedHostAndRejectsOtherForegroundWindows()
    {
        Assert.True(HostWindow.StartHidden(true,false,false));
        Assert.True(HostWindow.StartHidden(true,true,true));
        Assert.True(HostWindow.StartHidden(false,false,true));
        Assert.False(HostWindow.StartHidden(false,false,false));
        Assert.False(HostWindow.StartHidden(false,true,true));
        Assert.False(CodexWindow.SameForeground(0,0,false));
        Assert.False(CodexWindow.SameForeground(12,23,false));
        Assert.False(CodexWindow.SameForeground(12,12,true));
        Assert.True(CodexWindow.SameForeground(12,12,false));
    }
    [Fact]
    public void PreserveManualFollowUpsOnlyAndNeverReloadADraft()
    {
        Assert.True(CodexEngine.AllowQueue(El(new{desktop=true,followUp=true,queueIfBusy=true})));
        Assert.False(CodexEngine.AllowQueue(El(new{desktop=true,followUp=true})));
        Assert.False(CodexEngine.AllowQueue(El(new{desktop=true,queueIfBusy=true})));
        Assert.False(CodexEngine.AllowQueue(El(new{followUp=true,queueIfBusy=true})));
        Assert.True(DesktopSteering.EmptyDraft("\r\n\u200b"));
        Assert.False(DesktopSteering.EmptyDraft("\u200bX"));Assert.False(DesktopSteering.EmptyDraft("\ufffc"));
        Assert.True(DesktopSteering.EmptyPlaceholder("\ufffc","",true,false));
        Assert.False(DesktopSteering.EmptyPlaceholder("\ufffc",null,true,false));
        Assert.False(DesktopSteering.EmptyPlaceholder("\ufffc","",true,true));
        Assert.False(DesktopSteering.EmptyPlaceholder("\ufffc","",false,false));
        Assert.False(DesktopSteering.EmptyPlaceholder("\ufffc","nội dung",true,false));
        Assert.False(DesktopSteering.EmptyPlaceholder("\ufffc\ufffc","",true,false));
        Assert.False(DesktopSteering.EmptyDraft(new string(' ',64)));
        Assert.False(DesktopSteering.Idle(30000,null));Assert.False(DesktopSteering.Idle(30000,29000));
        Assert.True(DesktopSteering.Idle(30000,27000));
    }
    [Theory]
    [InlineData("Tốc độ Siêu nhanh","ultrafast")]
    [InlineData("Tốc độ Tiêu chuẩn","default")]
    [InlineData("Speed: Fast","priority")]
    [InlineData("Tốc độ Nhanh","priority")]
    [InlineData("Tốc độ không rõ","")]
    [InlineData("Action Fast","")]
    public void ReadBothTheBinaryAndMultiTierDesktopPicker(string title,string tier)
        =>Assert.Equal(tier,DesktopModes.MenuSpeed(title));
    [Fact]
    public void SpeedRadioMatchesOnlyTheLeadingOption()
    {
        Assert.Equal("priority",DesktopModes.SpeedOption("Nhanh Tốc độ gấp 1,5 lần"));
        Assert.Equal("ultrafast",DesktopModes.SpeedOption("Siêu nhanh The fastest available responses"));
        Assert.Equal("default",DesktopModes.SpeedOption("Tiêu chuẩn Tốc độ tiêu chuẩn"));
        Assert.Equal("",DesktopModes.SpeedOption("Build Fast"));
    }
}
