using System.Text;
using UmiLink;
using Pick=UmiLink.CodexEngine.ThreadChoice;

namespace UmiLink.Tests;

public sealed class ThreadJobTests:IDisposable
{
    private readonly DirectoryInfo dir=Directory.CreateTempSubdirectory("umi-receipts-");
    private long now=1_800_000_000_000;
    private static string Id()=>Guid.NewGuid().ToString("D");
    private ThreadJobBook Open()=>new(dir.FullName,()=>now);
    private static Pick[] Rows(int n)=>Enumerable.Range(0,n).Select(i=>new Pick(Id(),"sample",1_700_000_000_000L+i,true)).ToArray();
    private static JsonElement Packet(object value)=>JsonSerializer.SerializeToElement(value,Json.Options);
    [Fact]
    public void FiftyOutOfOrderReceiptsAreDurableScopedAndHaveNoPlaintext()
    {
        var b=Open();var owner=Id();var rid=Id();var picks=Rows(50);
        var (job,fresh)=b.Create(owner,rid,"delete",picks,true,true);
        Assert.True(fresh);
        Assert.False(b.Create(owner,rid,"delete",picks,true,true).Fresh);
        Assert.Throws<InvalidOperationException>(()=>b.Create(owner,rid,"delete",Rows(50),true,true));
        Assert.Throws<InvalidOperationException>(()=>b.Create(Id(),rid,"delete",picks,true,true));
        Assert.Throws<InvalidOperationException>(()=>b.Create(owner,Id(),"delete",picks,true,true));
        b.Start(job);
        Parallel.For(0,50,new ParallelOptions{MaxDegreeOfParallelism=2},i=>{
            b.Begin(job,i,picks[i]);
            b.Result(job,i,picks[i],"");
            b.Result(job,i,picks[i],"");
        });
        var done=b.Finish(job)!;
        Assert.True(done.Complete);Assert.Equal(50,done.Success);Assert.Equal(50,done.Finished);
        Assert.Empty(done.Issues);Assert.True(done.Alert);Assert.False(done.Seen);
        var file=File.ReadAllBytes(Path.Combine(dir.FullName,"thread-receipts.dat"));
        Assert.DoesNotContain(owner,Encoding.UTF8.GetString(file));Assert.DoesNotContain(rid,Encoding.UTF8.GetString(file));
        var reopened=Open();
        Assert.Empty(reopened.View(Id()));Assert.Null(reopened.Stop(Id(),rid));Assert.Null(reopened.Seen(Id(),rid));
        Assert.True(reopened.Seen(owner,rid)!.Seen);
        Assert.False(reopened.Create(owner,rid,"delete",picks,true,true).Fresh);
        Assert.True(Assert.Single(Open().View(owner)).Seen);
    }
    [Fact]
    public void InterruptedWorkCannotResumeAndCanOnlyConfirmTheUncertainItemOnce()
    {
        var b=Open();var owner=Id();var picks=Rows(50);
        var job=b.Create(owner,Id(),"delete",picks,false,true).Item;
        b.Start(job);
        b.Begin(job,0,picks[0]);b.Result(job,0,picks[0],"");
        b.Result(job,1,picks[1],"busy");b.Begin(job,2,picks[2]);
        var reopened=Open();var stopped=Assert.Single(reopened.View(owner));
        Assert.Empty(reopened.Running());Assert.Equal("stopped",reopened.Start(job)!.Phase);
        Assert.Equal("restart",stopped.Reason);Assert.Equal(3,stopped.Finished);Assert.Equal(1,stopped.Uncertain);
        Assert.Equal(1,stopped.Success);Assert.Equal(47,stopped.Total-stopped.Finished);
        var issue=Assert.Single(stopped.Issues,i=>i.Code=="verify");Assert.Equal(picks[2].Thread,issue.Thread);
        Assert.Equal(1,reopened.Confirm(job,issue with{Thread=Id()})!.Success);
        Assert.Equal(2,reopened.Confirm(job,issue)!.Success);Assert.Equal(2,reopened.Confirm(job,issue)!.Success);
        var final=Assert.Single(Open().View(owner));
        Assert.Equal("busy",Assert.Single(final.Issues).Code);Assert.Equal(0,final.Uncertain);
        Assert.Equal(3,final.Finished);Assert.True(final.Complete);
    }
    [Fact]
    public void StopOnlyFinishesClaimedItemsAndRevokeIsScoped()
    {
        var b=Open();var a=Id();var bId=Id();var picks=Rows(3);
        var job=b.Create(a,Id(),"delete",picks,true,true).Item;
        var waiting=b.Create(a,Id(),"delete",Rows(2),false,true).Item;
        var other=b.Create(bId,Id(),"delete",Rows(4),true,true).Item;
        Assert.Throws<InvalidOperationException>(()=>b.Create(a,Id(),"delete",Rows(1),false,true));
        b.Start(job);b.Begin(job,0,picks[0]);
        Assert.Equal("stopping",b.Stop(a,job.Id)!.Phase);
        Assert.Single(b.Begin(job,1,picks[1])!.Issues);
        Assert.Equal(1,b.Result(job,0,picks[0],"")!.Success);
        Assert.Equal("user",b.Finish(job)!.Reason);
        Assert.True(b.Stop(a,waiting.Id)!.Complete);
        Assert.Equal("stopped",b.Start(waiting)!.Phase);
        b.Revoke(a,true);
        Assert.Equal(waiting.Id,Assert.Single(b.View(a)).Id);
        Assert.Null(b.Find(a,job.Id));Assert.Equal(other.Id,Assert.Single(b.Running()).Id);
        b.Revoke(a,false);Assert.Empty(b.View(a));Assert.Single(b.View(bId));
    }
    [Fact]
    public void ReceiptsHaveABoundedLifetimeAndHistory()
    {
        var b=Open();var owner=Id();
        for(int i=0;i<12;i++){
            now++;
            b.Stop(owner,b.Create(owner,Id(),"delete",Rows(1),false,false).Item.Id);
        }
        Assert.Equal(8,Open().View(owner).Length);
        now+=ThreadJobBook.Lifetime+2;Assert.Empty(b.View(owner));Assert.Empty(Open().View(owner));
    }
    [Fact]
    public void TimeoutsAndPartialPagesCannotProveDeletion()
    {
        var id=Id();
        Assert.True(ThreadVerification.Missing(new InvalidOperationException("thread not loaded: "+id),id));
        Assert.False(ThreadVerification.Missing(new InvalidOperationException("thread not loaded: "+Id()),id));
        Assert.False(ThreadVerification.Missing(new IOException("thread not loaded: "+id),id));
        Assert.Equal("timeout",ThreadVerification.Classify(new TimeoutException(),false));
        Assert.Equal("verify",ThreadVerification.Classify(new TimeoutException(),true));
        Assert.Equal("verify",ThreadVerification.Classify(new IOException(),true));
        Assert.Equal("busy",ThreadVerification.Classify(new InvalidOperationException("active writer"),true));
        Assert.Equal("thread/deleted",ThreadVerification.EventFor("delete"));
        Assert.True(ThreadVerification.EmptyMatch(Packet(new{data=Array.Empty<object>()})));
        Assert.False(ThreadVerification.EmptyMatch(Packet(new{data=Array.Empty<object>(),nextCursor="next"})));
        Assert.False(ThreadVerification.EmptyMatch(Packet(new{data=new[]{new{id}}})));
        Assert.False(ThreadVerification.EmptyMatch(Packet(new{error="oops"})));
    }
    [Fact]
    public void RecheckRequiresRightProjectThreadAndDestination()
    {
        string id=Id(),home=dir.FullName;
        var folder=new Folder("fixture","Fixture",home,false);
        var row=Packet(new{id,cwd=home,path=Path.Combine(home,"archived_sessions","rollout-"+id+".jsonl")});
        Assert.True(ThreadVerification.AtDestination("archive",id,row,folder,home));
        Assert.False(ThreadVerification.AtDestination("unarchive",id,row,folder,home));
        Assert.False(ThreadVerification.AtDestination("delete",id,row,folder,home));
        Assert.False(ThreadVerification.AtDestination("archive",Id(),row,folder,home));
        Assert.False(ThreadVerification.AtDestination("archive",id,row,folder with{Path=Path.Combine(home,"other")},home));
    }
    public void Dispose(){dir.Delete(true);}
}
