using UmiLink;

namespace UmiLink.Tests;

public sealed class ComposerTests:IDisposable
{
    private readonly DirectoryInfo work=Directory.CreateTempSubdirectory("umi-mentions-");
    private static JsonElement El(object value)=>JsonSerializer.SerializeToElement(value,Json.Options);
    private static string Id()=>Guid.NewGuid().ToString();
    private Folder Project=>new("work","Work",work.FullName,false);

    [Fact]
    public void ResultsStayRelativeAndSkipHiddenFilesBuildTreesAndCredentials()
    {
        Directory.CreateDirectory(Path.Combine(work.FullName,"Bản nháp"));
        Directory.CreateDirectory(Path.Combine(work.FullName,"node_modules"));
        Directory.CreateDirectory(Path.Combine(work.FullName,".local"));
        foreach(string name in new[]{"Bản nháp/Ghi chú.md","paper.txt",".env","signing.pem","id_rsa","secrets.json","node_modules/hidden.md",".local/test.txt"})
            File.WriteAllText(Path.Combine(work.FullName,name),"private file contents must not leave the PC");
        var all=ComposerCatalog.Files(Project,CancellationToken.None);
        Assert.Equal(3,all.Length);
        Assert.Contains(all,x=>x.Kind=="folder"&&x.Token=="@\"Bản nháp/\"");
        var found=Assert.Single(ComposerCatalog.Filter(all,"ghi chu"));
        Assert.Equal("@\"Bản nháp/Ghi chú.md\"",found.Token);
        var json=El(found.Display()).GetRawText();
        Assert.DoesNotContain(work.Name,json);Assert.DoesNotContain("private file contents",json);
        Assert.Empty(ComposerCatalog.Filter(all,"../../"));
        Assert.Empty(ComposerCatalog.Files(Project with{Path=Path.GetPathRoot(work.FullName)!},CancellationToken.None));
        Assert.Empty(ComposerCatalog.Files(Project with{Path=@"\\example.invalid\share"},CancellationToken.None));
        File.WriteAllText(Path.Combine(work.FullName,"Bản nháp","paper.txt"),"");
        var duplicates=ComposerCatalog.Filter(ComposerCatalog.Files(Project,CancellationToken.None),"paper");
        Assert.Equal(2,duplicates.Length);
        Assert.NotEqual(duplicates[0].Token,duplicates[1].Token);
        Assert.NotEqual(duplicates[0].Key,duplicates[1].Key);
    }
    [Fact]
    public void OnlyEnabledSkillsOnThisProjectAndInstalledCallableAppsCanBeSelected()
    {
        string path=Path.Combine(work.FullName,"folder","SKILL.md");
        object Skill(bool enabled)=>new{path,name="doc-helper",enabled,@interface=new{displayName="Tài liệu"}};
        var skill=Assert.Single(ComposerCatalog.Skills(El(new{data=new[]{
            new{cwd=work.FullName,skills=new[]{Skill(false),Skill(true),Skill(true)}},
            new{cwd=work.FullName+"-other",skills=new object[]{new{enabled=true,path,name="other"}}}
        }}),Project));
        Assert.Empty(ComposerCatalog.Skills(El(new{data=new[]{new{cwd=work.FullName,skills=new[]{Skill(false)}}}}),Project));
        Assert.Equal("$doc-helper",skill.Token);
        Assert.DoesNotContain(work.Name,El(skill.Display()).GetRawText());
        object App(string id,bool enabled,bool callable)=>new{id,enabled,callable,runtimeName="demo"};
        var app=Assert.Single(ComposerCatalog.Apps(El(new{apps=new[]{App("demo",true,true),App("off",false,true),App("hidden",true,false)}}),
            [El(new{data=new[]{new{id="demo",isAccessible=true,isEnabled=true,name="Demo App"}}})]));
        Assert.Equal("$demo-app",app.Token);Assert.Equal("app://demo",app.Path);
        object Plugin(bool installed,bool enabled,string availability)=>new{installed,enabled,availability,id="notes@local",name="notes"};
        var plugin=Assert.Single(ComposerCatalog.Plugins(El(new{marketplaces=new[]{new{plugins=new[]{
            Plugin(false,true,"AVAILABLE"),Plugin(true,false,"AVAILABLE"),Plugin(true,true,"BLOCKED"),Plugin(true,true,"AVAILABLE")
        }}}})));
        Assert.Equal("plugin://notes@local",plugin.Path);
        string text="Dùng $doc-helper và $demo-app với @notes";
        ComposerCatalog.Entry[] enabled=[skill,app,plugin];
        var refs=El(enabled.Select(e=>new{e.Key,e.Kind,path="untrusted"}).ToArray());
        var parts=ComposerCatalog.Attach(Attachment.Input(default,text),text,refs,enabled);
        var input=El(parts);
        Assert.Equal("skill",input[1].Str("type"));Assert.Equal(path,input[1].Str("path"));
        Assert.Equal("mention",input[2].Str("type"));Assert.Equal(app.Path,input[2].Str("path"));
        Assert.Equal("mention",input[3].Str("type"));Assert.Equal(plugin.Path,input[3].Str("path"));
        Assert.DoesNotContain("untrusted",input.GetRawText());
        Assert.Throws<InvalidOperationException>(()=>ComposerCatalog.Attach([],text,refs,[app,plugin]));
        Assert.Throws<InvalidOperationException>(()=>ComposerCatalog.Attach([],text+"-typo",refs,enabled));
        Assert.Throws<InvalidOperationException>(()=>ComposerCatalog.Attach([],text,El(new[]{new{kind="skill",key="fake",path}}),enabled));
        Assert.Throws<InvalidOperationException>(()=>ComposerCatalog.Attach([],text,El(Enumerable.Repeat(new{skill.Kind,skill.Key},9)),enabled));
        var client=Id();
        object Queue(object[] messages)=>new{data=new[]{new{id="receipt",clientUserMessageId=client,input=messages}}};
        Assert.Equal("receipt",QueuedInputs.Recover(El(Queue(parts)),client,parts));
        var edited=parts.ToArray();edited[3]=new{type="mention",name=plugin.Name,path="plugin://changed"};
        Assert.Empty(QueuedInputs.Recover(El(Queue(edited)),client,parts));
        Assert.Empty(QueuedInputs.Recover(El(Queue(parts[..^1])),client,parts));
    }
    [Fact]
    public void CompletionWindowIsBoundedScopedAndIdempotentAcrossWriters()
    {
        var feed=new TurnCompletions();
        var thread=Id();var turn=Id();long at=Json.Now;
        Assert.False(feed.Finish("shared",thread,"",at));
        Assert.False(feed.Finish("shared","invalid",turn,at));
        Assert.True(feed.Finish("shared",thread,turn,at));
        Assert.False(feed.Finish("shared",thread,turn,at+1));
        Assert.True(feed.Finish("other",Id(),Id(),at+2));
        var snapshot=feed.View(at+3,x=>x.Project=="shared");
        Assert.Equal(2,snapshot.Through);Assert.Equal(turn,Assert.Single(snapshot.Items).Turn);
        for(int i=0;i<36;i++)Assert.True(feed.Finish("other",thread,Id(),at+5));
        Assert.Equal(24,feed.View(at+6,_=>true).Items.Length);
        Assert.Empty(feed.View(at+901_000,_=>true).Items);
        feed.Clear();
        var next=feed.View(at+901_001,_=>true);
        Assert.NotEqual(snapshot.Epoch,next.Epoch);Assert.Equal(0,next.Through);
    }
    [Fact]
    public void DesktopCompletionRejectsOldHistoryAbortsAndUnrelatedPayloadText()
    {
        var source=new DesktopActivity();var thread=Id();
        string file=Path.Combine(work.FullName,"session.jsonl");
        string Event(string name,string id,int time=0)=>JsonSerializer.Serialize(new{timestamp=DateTime.UtcNow.AddMinutes(time).ToString("O"),
            type="event_msg",payload=new{type=name,turn_id=id,last_agent_message="not collected"}})+"\n";
        File.WriteAllText(file,Event("task_complete",Id(),-5));source.Inspect(thread,file);
        Assert.False(source.TryFinished(out _));
        File.AppendAllText(file,Event("turn_aborted",Id())+Event("error",Id()));
        source.Inspect(thread,file);Assert.False(source.TryFinished(out _));
        var first=Id();var second=Id();
        File.AppendAllText(file,Event("task_started",first)+Event("task_complete",first)+Event("task_started",second));
        Assert.Equal(second,source.Inspect(thread,file));
        Assert.True(source.TryFinished(out var done));Assert.Equal(first,done!.Turn);
        var partial=Event("task_complete",second);
        File.AppendAllText(file,partial[..^8]);source.Inspect(thread,file);
        Assert.False(source.TryFinished(out _));
        File.AppendAllText(file,partial[^8..]);source.Inspect(thread,file);
        Assert.True(source.TryFinished(out var result));Assert.Equal(second,result!.Turn);
        source.Inspect(thread,file);Assert.False(source.TryFinished(out _));
    }
    public void Dispose()
    {
        if(work.Name.StartsWith("umi-mentions-",StringComparison.Ordinal)&&work.LinkTarget==null&&work.FullName.StartsWith(
            Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase))work.Delete(true);
    }
}
