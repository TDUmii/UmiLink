using System.Text;
using UmiLink;
namespace UmiLink.Tests;

public sealed class ManagementTests:IDisposable
{
    private readonly DirectoryInfo area=Directory.CreateTempSubdirectory("umi-management-");
    private static string Id()=>Guid.NewGuid().ToString();
    private static JsonElement El(object v)=>JsonSerializer.SerializeToElement(v,Json.Options);
    private static object Pick(string id,bool archived=false)=>new{thread=id,project="demo",updated=50000L,archived};
    [Theory]
    [InlineData("archive",false)]
    [InlineData("unarchive",true)]
    [InlineData("delete",false)]
    [InlineData("delete",true)]
    public void EachActionHasAnExplicitThreadSet(string action,bool archived)
    {
        var entries=Enumerable.Range(0,50).Select(_=>Pick(Id(),archived)).ToArray();
        var (verb,rows)=CodexEngine.ReadChoices(El(new{action,items=entries,rid=Id(),count=50,confirmed=true}));
        Assert.Equal(action,verb);Assert.Equal(50,rows.Length);Assert.All(rows,r=>Assert.Equal(archived,r.Archived));
    }
    [Fact]
    public void InvalidBulkRequestsAreRejectedBeforeAnyChanges()
    {
        var a=Pick(Id());
        var entries=Enumerable.Range(0,51).Select(_=>Pick(Id())).ToArray();
        void Reject(object o)=>Assert.Throws<InvalidOperationException>(()=>CodexEngine.ReadChoices(El(o)));
        Reject(new{action="archive",items=entries,rid=Id()});
        Reject(new{action="archive",items=new[]{a,a},rid=Id()});
        Reject(new{action="archive",items=new[]{Pick(Id(),true)},rid=Id()});
        Reject(new{action="unarchive",items=new[]{a},rid=Id()});
        Reject(new{action="delete",items=new[]{a},rid=Id(),confirmed=false,count=1});
        Reject(new{action="delete",items=new[]{a},rid=Id(),confirmed=true,count=2});
        Reject(new{action="delete",items=Array.Empty<object>(),rid=Id(),confirmed=true,count=0});
        Reject(new{action="delete",items=new[]{Pick("not-an-id")},rid=Id(),confirmed=true,count=1});
        Reject(new{action="shell",items=new[]{a},rid=Id()});
        Reject(new{action="delete",items=new[]{new{thread=Id(),project="demo",updated=50000}},rid=Id(),confirmed=true,count=1});
    }
    [Fact]
    public void RecheckIdentityProjectTimeAndArchiveStateAgainstCodex()
    {
        var root=area.FullName;string id=Id();var f=new Folder("demo","",root,false);
        var target=new CodexEngine.ThreadChoice(id,f.Id,50000,false);
        JsonElement Thread(string path)=>El(new{id,path,cwd=root,updatedAt=50});
        string live=Path.Combine(root,"sessions",id+".jsonl");
        string archive=Path.Combine(root,"archived_sessions",id+".jsonl");
        Assert.True(CodexEngine.SameTarget(target,Thread(live),f,root));
        Assert.False(CodexEngine.SameTarget(target,Thread(archive),f,root));
        Assert.True(CodexEngine.SameTarget(target with{Archived=true},Thread(archive),f,root));
        Assert.False(CodexEngine.SameTarget(target with{Updated=61000},Thread(live),f,root));
        Assert.False(CodexEngine.SameTarget(target with{Thread=Id()},Thread(live),f,root));
        Assert.False(CodexEngine.SameTarget(target with{Project="other"},Thread(live),f,root));
        Assert.False(CodexEngine.SameTarget(target,Thread(live),f with{Path=root+"-other"},root));
        Assert.False(CodexEngine.SameTarget(target,Thread(Path.Combine(root,"sessions-copy",id+".jsonl")),f,root));
    }
    [Fact]
    public void DesktopLifecycleFollowsAppendsAcrossBlocksAndPartialWrites()
    {
        string path=Path.Combine(area.FullName,"rollout.jsonl"),id=Id(),turn=Id();
        string Marker(string type)=>JsonSerializer.Serialize(new{timestamp="2026-12-29T09:10:11.122Z",ordinal=10,type="event_msg",payload=new{type,turn_attribution=new{},turn_id=turn}})+"\n";
        var watch=new DesktopActivity();
        File.WriteAllText(path,Marker("task_started")+new string('!',180000)+"\n");
        Assert.Equal(turn,watch.Inspect(id,path));
        File.AppendAllText(path,JsonSerializer.Serialize(new{timestamp="2026-12-29T09:10:16.122Z",type="response_item",payload=new{type="message",text=Marker("turn_aborted")}})+"\n");
        Assert.Equal(turn,watch.Inspect(id,path));
        var end=Marker("task_complete");
        File.AppendAllText(path,end[..83]);Assert.Equal(turn,watch.Inspect(id,path));
        File.AppendAllText(path,end[83..]);Assert.Equal("",watch.Inspect(id,path));
        turn=Id();
        File.AppendAllText(path,Marker("task_started"));Assert.Equal(turn,watch.Inspect(id,path));
        File.AppendAllText(path,Marker("turn_aborted"));Assert.Equal("",watch.Inspect(id,path));
        File.WriteAllText(path,Marker("task_started"));Assert.Equal(turn,watch.Inspect(id,path));
        File.Delete(path);Assert.Equal("",watch.Inspect(id,path));
    }
    [Fact]
    public void DesktopCompletionCursorEmitsOnlyExplicitCompletedTurns()
    {
        string path=Path.Combine(area.FullName,"completion.jsonl"),id=Id(),turn=Id();
        string Mark(string type)=>JsonSerializer.Serialize(new{
            timestamp=DateTime.UtcNow.ToString("O"),ordinal=11,type="event_msg",
            payload=new{type,turn_attribution=new{},turn_id=turn}})+"\n";
        var watch=new DesktopActivity();
        File.WriteAllText(path,Mark("task_started")+Mark("task_complete"));
        Assert.Equal("",watch.Inspect(id,path));
        Assert.True(watch.TryFinished(out var done));
        Assert.Equal(turn,done!.Turn);Assert.Equal(id,done.Thread);
        Assert.False(watch.TryFinished(out _));
        File.AppendAllText(path,Mark("turn_aborted"));
        watch.Inspect(id,path);Assert.False(watch.TryFinished(out _));
    }
    [Fact]
    public void ExactReceiptUsesTheClientIdNotMessageText()
    {
        string id=Id(),turn=Id();
        var history=El(new{data=new[]{new{id=turn,items=new[]{new{type="userMessage",clientId=id,text="same"},new{type="agentMessage",clientId=Id(),text="same"}}}}});
        Assert.Equal(turn,CodexEngine.ReceiptTurn(history,id));
        Assert.Empty(CodexEngine.ReceiptTurn(history,Id()));Assert.Empty(CodexEngine.ReceiptTurn(history,""));
        Assert.True(DesktopSteering.Preview("Xem trước tin nhắn thứ 1 trong hàng đợi: Đổi sang màu xanh","Đổi sang màu xanh"));
        Assert.True(DesktopSteering.Preview("Preview queued message 3: Add more tests","Add more tests"));
        Assert.False(DesktopSteering.Preview("Send: Add more tests","Add more tests"));
        Assert.False(DesktopSteering.Preview("Preview queued message 1: Same…","Same but different message"));
        Assert.False(DesktopSteering.Preview("Preview queued message 1: hello world","hello"));
    }
    [Fact]
    public void NativeQueuePreviewAndSteerActionMustShareAVisibleRow()
    {
        var anchor=new System.Windows.Rect(661,790,470,20);
        Assert.True(DesktopSteering.SameRow(anchor,new System.Windows.Rect(1138,788,123,24)));
        Assert.False(DesktopSteering.SameRow(anchor,new System.Windows.Rect(1138,826,123,24)));
        Assert.False(DesktopSteering.SameRow(anchor,new System.Windows.Rect(1138,805,123,24)));
        Assert.False(DesktopSteering.SameRow(anchor,System.Windows.Rect.Empty));
        Assert.False(DesktopSteering.SameRow(new System.Windows.Rect(0,0,0,20),anchor));
    }
    [Fact]
    public void ReopeningAfterTheDeadlineNeverSendsMissedMessages()
    {
        long now=100000;
        MessageSchedule Open()=>new(area.FullName,()=>now);
        var b=Open();var owner=Id();var thread=Id();var f=new Folder("demo","",area.FullName,false);
        var waiting=b.Store(owner,f,thread,"tin thử",now+60000,Id(),false);
        Assert.True(b.HasPending(thread));
        now=waiting.Due+1;b=Open();
        Assert.Empty(b.Ready());Assert.Equal("expired",Assert.Single(b.View(owner)).State);Assert.False(b.HasPending(thread));
        Assert.True(b.ForgetFinished(thread));Assert.Empty(Open().View(owner));
    }
    [Fact]
    public void ReceiptSurvivesRestartAndDoesNotUseAWaitingSlot()
    {
        long now=100000;
        MessageSchedule Open()=>new(area.FullName,()=>now);
        var b=Open();var owner=Id();var thread=Id();var f=new Folder("demo","",area.FullName,false);
        var task=b.Store(owner,f,thread,"tin thử",now+60000,Id(),false);
        now=task.Due;b.Finish(b.Claim(task,true)!,"queued");b=Open();
        var queued=Assert.Single(b.View(owner));Assert.Equal("",queued.Text);Assert.Equal("queued",queued.State);
        Assert.True(b.HasPending(thread));Assert.False(b.ForgetFinished(thread));
        Assert.True(b.HasUnconfirmed(thread));Assert.False(b.HasUnconfirmed(Id()));
        now+=1500;Assert.True(b.CheckReceipt(queued,"accepted"));Assert.False(b.CheckReceipt(queued,"review"));
        Assert.Empty(b.View(owner));Assert.Empty(Open().View(CodexEngine.WindowsOwner));
        var saved=Assert.Single(Open().Snapshot(owner).Confirmed);Assert.Equal("accepted",saved.State);Assert.Equal(now,saved.Changed);
        Assert.Equal(task.Due,saved.Due);Assert.False(b.HasPending(thread));Assert.False(b.HasUnconfirmed(thread));
        Assert.Throws<InvalidOperationException>(()=>b.Store(owner,f,thread,"x",now+120000,Id(),false,saved.Id,queued.Revision));
        for(int i=0;i<MessageSchedule.Limit;i++)b.Store(owner,f,thread,"next",now+120000,Id(),false);
        now+=150000;Assert.True(b.ExpireOverdue());Assert.Empty(b.Ready());Assert.False(b.ExpireOverdue());
    }
    public void Dispose()
    {
        if(area.Name.StartsWith("umi-management-",StringComparison.Ordinal)&&area.LinkTarget==null&&
            area.FullName.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase))area.Delete(true);
    }
}
