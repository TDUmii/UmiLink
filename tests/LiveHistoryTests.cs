using UmiLink;
using Part=UmiLink.CodexEngine.PartView;

namespace UmiLink.Tests;

public sealed class LiveHistoryTests : IDisposable
{
    private readonly DirectoryInfo root=Directory.CreateTempSubdirectory("umi-live-");
    private readonly string file,thread=Guid.NewGuid().ToString("D");
    private readonly LiveHistory feed;
    private readonly List<JsonElement> sent=[];
    private long now=100;
    private bool connected=true;
    public LiveHistoryTests()
    {
        file=Path.Combine(root.FullName,"rollout-"+thread+".jsonl");
        File.WriteAllText(file,"first");feed=new LiveHistory(()=>now);
    }
    private static string Id()=>Guid.NewGuid().ToString("D");
    private void Record(object o)=>sent.Add(JsonSerializer.SerializeToElement(o,Json.Options));
    private LiveHistory.Page Observe(string rid,Part[]? rows=null,string baseline="",string actor="alpha",string project="A",string? id=null)
        =>feed.Observe(actor,rid,project,id??thread,file,ActivityView.Stamp(file),rows,baseline,()=>connected,Record);
    private static Part Message(string id,string text)=>new(id,"assistant",text,0);

    [Fact]
    public void AChangedFileSendsOnlyOneOpaqueSignalUntilRearmed()
    {
        var rid=Id();Assert.True(Observe(rid,[Message("a","private text")]).Live);
        feed.Poll();Assert.Empty(sent);
        File.AppendAllText(file,"second");feed.Poll();File.AppendAllText(file,"third");feed.Poll();
        var packet=Assert.Single(sent);Assert.Equal(2,packet.EnumerateObject().Count());
        Assert.Equal("historyChanged",packet.Str("kind"));Assert.Equal(rid,packet.Str("watch"));
        var next=Id();Observe(next);feed.Poll();Assert.Single(sent);
        File.AppendAllText(file,"fourth");feed.Poll();Assert.Equal(next,sent.Last().Str("watch"));
    }

    [Fact]
    public void LateUnsubscribeAndOldSignalsDoNotDisturbTheCurrentViewer()
    {
        var old=Id();var next=Id();Observe(old);Observe(next);
        feed.Forget("alpha",old);feed.Forget("other",next);
        File.AppendAllText(file,"2");feed.Poll();
        Assert.Equal(next,Assert.Single(sent).Str("watch"));
        feed.Forget("alpha",next);Assert.Equal(0,feed.Count);
    }

    [Fact]
    public void PermissionLossExpiryResetAndDisposalDropTheWatch()
    {
        Observe(Id());connected=false;File.AppendAllText(file,"2");feed.Poll();
        Assert.Empty(sent);Assert.Equal(0,feed.Count);
        connected=true;Observe(Id());now+=LiveHistory.LeaseMs;File.AppendAllText(file,"3");feed.Poll();
        Assert.Equal(0,feed.Count);Assert.Empty(sent);
        Observe(Id());feed.Reset();Assert.Equal(0,feed.Count);
        Observe(Id());feed.Dispose();Assert.False(Observe(Id()).Live);Assert.Empty(sent);
    }

    [Fact]
    public void StaleOrForeignBaselinesAlwaysGetACompleteReply()
    {
        var rid=Id();var rows=new[]{Message("A","prior")};Observe(rid,rows);
        Assert.Null(Observe(Id(),rows,rid,actor:"other").Reuse);
        Assert.Null(Observe(Id(),rows,rid,project:"other").Reuse);
        Observe(rid,rows);Assert.Null(Observe(Id(),rows,rid,id:Id()).Reuse);
        Observe(rid,rows);Assert.Null(Observe(Id(),rows,Id()).Reuse);
        Observe(rid,rows);now+=LiveHistory.LeaseMs+1;
        var stale=Observe(Id(),rows,rid);Assert.Null(stale.Reuse);Assert.Equal(rows,stale.Rows);
    }

    [Fact]
    public void ShiftedPagesCanReuseOldRowsButChangedToolMetadataIsRefreshed()
    {
        var first=Id();var tool=new Part("c","tool","same",120,State:"inProgress",Kind:"command");
        var old=new[]{Message("a","skip"),Message("b","keep"),tool};
        Observe(first,old);Observe(Id(),null,first);
        var page=Observe(Id(),[old[1],tool with {State="completed",ExitCode=0},Message("d","final")],first);
        Assert.Equal(new LiveHistory.Reuse(first,1,1),page.Reuse);
        Assert.Equal(2,page.Rows.Length);Assert.Equal("completed",page.Rows[0].State);
    }

    [Fact]
    public void RepeatedRowsStayOutOfTheWirePayload()
    {
        var initial=Id();
        var rows=Enumerable.Range(0,55).Select(i=>Message(i.ToString(),new string('x',1700))).ToArray();
        Observe(initial,rows);
        var update=Message("tail","Answer");
        var next=Observe(Id(),[..rows,update],initial);
        Assert.Equal(update,Assert.Single(next.Rows));
        Assert.Equal(new LiveHistory.Reuse(initial,0,55),next.Reuse);
        Assert.True(Json.Bytes(next).Length*100<Json.Bytes(rows).Length);
    }

    [Fact]
    public void MalformedOrUnavailableFileCannotEnableTheFastPath()
    {
        var rows=new[]{Message("a","private")};
        var missing=feed.Observe("alpha",Id(),"A",thread,null,"",rows,"",()=>true,Record);
        Assert.False(missing.Live);Assert.Equal(rows,missing.Rows);
        Assert.False(Observe("bad",rows).Live);Assert.Equal(0,feed.Count);
        connected=false;Assert.False(Observe(Id(),rows).Live);
        Assert.Empty(sent);
    }
    public void Dispose()
    {
        feed.Dispose();
        if(root.FullName.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)&&
            root.Name.StartsWith("umi-live-")&&root.LinkTarget==null){
            File.Delete(file);root.Delete();
        }
    }
}
