using System.Text;
using UmiLink;

namespace UmiLink.Tests;

public sealed class DeliveryTests : IDisposable
{
    private readonly DirectoryInfo area=Directory.CreateTempSubdirectory("umi-delivery-");
    private readonly string thread=Guid.NewGuid().ToString("D");
    private readonly string owner=Json.Id();
    private readonly Folder folder;
    private long now=1_800_000_000_000;
    private static string Id()=>Guid.NewGuid().ToString("D");
    private MessageSchedule Open()=>new(area.FullName,()=>now);
    public DeliveryTests()=>folder=new Folder("work","Work",area.FullName,false);
    private MessageSchedule.Job Add(MessageSchedule b,string? request=null,bool remote=false)=>
        b.Store(owner,folder,thread,"Nội dung tin mẫu",now+60_000,request??Id(),remote);
    private static JsonElement Element(object o)=>JsonSerializer.SerializeToElement(o,Json.Options);
    [Fact]
    public void DesktopActivationIsLimitedToOneFreshManualSubmission()
    {
        var inputs=new QueuedInputs();
        QueuedInputs.Entry Entry(bool native=true,bool timer=false,string turn="")=>
            inputs.Track(QueuedInputs.Direct(Id(),owner,folder,thread,false,Id(),turn,now),
                Attachment.Input(default,"test"),timer,1,false,native)!;
        var one=Entry();
        Assert.Single(Enumerable.Range(0,32).AsParallel().Where(_=>one.OfferDesktop(now)));
        Assert.False(Entry(false).OfferDesktop(now));
        Assert.False(Entry(timer:true).OfferDesktop(now));
        Assert.False(Entry(turn:Id()).OfferDesktop(now));
        Assert.False(Entry().OfferDesktop(now+8000));
        Assert.False(Entry().OfferDesktop(now-1));
        Assert.True(Entry().OfferDesktop(now+7999));
        Assert.False(new Prefs().DesktopFirst);
    }
    [Fact]
    public void DesktopActivationNeverAcceptsAnAddressOrMessageFromTheClient()
    {
        Assert.Equal("codex://threads/"+thread,DesktopRoute.Address(thread.ToUpperInvariant())?.AbsoluteUri);
        foreach(var id in new[]{"",Guid.Empty.ToString(),thread+"?text=hello",thread+"/../other","file:///test",
            " "+thread,thread.Replace("-",""),"codex://threads/"+thread})Assert.Null(DesktopRoute.Address(id));
    }
    [Fact]
    public void ParallelAnchorSkipsInProgressAndInterruptedHistory()
    {
        JsonElement Turns(params object[] data)=>Element(new{data});
        var busy=new{id="busy",status="inProgress"};
        var old=new{id="old",status="completed"};
        var aborted=new{id="stopped",status="interrupted"};
        Assert.Equal("old",CodexEngine.ParallelAnchor(Turns(busy,aborted,old),"busy"));
        Assert.Empty(CodexEngine.ParallelAnchor(Turns(aborted,busy),"busy"));
        Assert.Empty(CodexEngine.ParallelAnchor(Turns(old),"old"));
        Assert.Empty(CodexEngine.ParallelAnchor(Turns(),""));
        Assert.Throws<InvalidOperationException>(()=>CodexEngine.ParallelAnchor(default,""));
    }
    [Fact]
    public void ReceiptsAreScopedToDeviceRequestAndQuestionAndNeverCacheInputs()
    {
        var table=new DeliveryReceipts(()=>now);
        var rid=Id();var ticket=Json.Id();
        var request=Element(new{op="decision",rid,thread,project="work",ticket,answers=new{reply="private"}});
        var key=DeliveryReceipts.Scope.From(request,owner);
        var entry=table.Begin(key,false,true)!;
        Assert.Null(table.Begin(key,false,true));
        string State(DeliveryReceipts.Scope k)=>Element(table.Lookup(k,true)).Str("state");
        Assert.Equal("pending",State(key));
        entry.Record(new{kind="decisionProgress",ticket,rid,phase="checking"});
        entry.Record(new{kind="decisionAck",ticket="other",rid,accepted=true});
        entry.Record(new{kind="decisionAck",ticket,rid=Id(),accepted=true});
        Assert.Equal("pending",State(key));
        entry.Record(new{kind="decisionAck",ticket,rid,accepted=true,choiceToken="private",answers="private"});
        var read=DeliveryReceipts.Scope.From(Element(new{operation="decision",client=rid,thread,project="work",ticket}),owner,true);
        Assert.Equal(key,read);
        var ack=Element(table.Lookup(read,false));
        Assert.Equal("decisionAck",ack.Str("kind"));Assert.True(ack.Is("accepted"));Assert.DoesNotContain("private",ack.GetRawText());
        foreach(var changed in new[]{key with{Actor=Json.Id()},key with{Ticket=Json.Id()},key with{Operation="send"},key with{Thread=Id()},key with{Project="elsewhere"}})
            Assert.Equal("unknown",State(changed));
        table.Revoke(owner,true);
        Assert.Equal("unknown",State(read));
        entry.Record(new{kind="decisionAck",ticket,rid,accepted=true});
        Assert.Equal("unknown",State(read));
    }
    [Fact]
    public void OnlyFinalDeliveryCanAcknowledgeAnInputAndOldResultsExpire()
    {
        var table=new DeliveryReceipts(()=>now);
        var rid=Id();
        var key=new DeliveryReceipts.Scope(owner,rid,"steer","work",thread,"");
        var entry=table.Begin(key,true,false)!;
        entry.Record(new{kind="opening",rid,thread,project="work",title="private"});
        entry.Record(new{kind="accepted",rid,thread,project="work",steering=true});
        entry.EndRequest();
        Assert.Equal("pending",Element(table.Lookup(key,true)).Str("state"));
        entry.Record(new{kind="steerResult",rid,thread,project="work",result="queued",input="private"});
        Assert.Equal("unknown",Element(table.Lookup(key,false)).Str("state"));
        var real=Element(table.Lookup(key,true));
        Assert.Equal("queued",real.Str("result"));Assert.DoesNotContain("private",real.GetRawText());
        entry.Record(new{kind="error",rid,message="private"});
        Assert.Equal("queued",Element(table.Lookup(key,true)).Str("result"));
        now+=600_000;
        Assert.Equal("unknown",Element(table.Lookup(key,true)).Str("state"));
        var stopped=key with{Client=Id()};
        table.Begin(stopped,true,false)!.EndRequest();
        Assert.Equal("unknown",Element(table.Lookup(stopped,true)).Str("state"));
        var fresh=key with{Client=Id(),Thread="",Operation="send"};
        var next=table.Begin(fresh,true,false)!;
        next.Record(new{kind="accepted",rid=fresh.Client,thread,project="work",desktop=true,queued=false});
        Assert.Equal(thread,Element(table.Lookup(fresh,true)).Str("thread"));
        for(int i=0;i<1024;i++){now++;Assert.NotNull(table.Begin(fresh with{Client=Id()},false,false));}
        Assert.Equal("unknown",Element(table.Lookup(fresh,true)).Str("state"));
    }
    [Fact]
    public void LostManualAcknowledgementNeedsASingleExactMatchEvenWithAnImage()
    {
        var client=Id();
        object[] input=[new{type="text",text="example"},new{type="image",url="data:image/jpeg;base64,QUJD"}];
        object Row(string rid,string key,object[] parts)=>new{id=key,clientUserMessageId=rid,input=parts};
        var same=Row(client,"key",input);
        string Find(params object[] rows)=>QueuedInputs.Recover(Element(new{data=rows}),client,input);
        Assert.Equal("key",Find(same));
        Assert.Empty(Find());
        Assert.Empty(Find(Row(Id(),"key",input)));
        Assert.Empty(Find(same,same));
        Assert.Empty(Find(Row(client,"key",[input[0]])));
        Assert.Empty(Find(Row(client,"key",[input[0],new{type="image",url="data:image/jpeg;base64,MDEy"}])));
        Assert.Empty(Find(Row(client,new string('a',161),input)));
        Assert.Empty(QueuedInputs.Recover(Element(new{data=new[]{same},nextCursor="more"}),client,input));
    }

    [Fact]
    public void QueueReceiptMustBelongToTheExactSend()
    {
        var id=Id(); var a=Element(new {queuedSubmission=new {clientUserMessageId=id,id="q",input=new[]{new {type="text",text="a"}}}});
        Assert.True(CodexEngine.ValidReceipt(a,id));
        Assert.False(CodexEngine.ValidReceipt(a,Id()));
        Assert.False(CodexEngine.ValidReceipt(default,id));
        Assert.False(CodexEngine.ValidReceipt(Element(new {queuedSubmission=new{clientUserMessageId=id}}),id));
    }
    [Fact]
    public void NeverSendPathsOrAttachmentsInQueuePreview()
    {
        var sample=Element(new {data=new[]{new {clientUserMessageId=Id(),input=new object[]{new {type="image",url="secret"},new {type="localImage",path="private"},new {type="text",text=new string('x',800)}}}}});
        var item=Assert.Single(CodexEngine.QueuePreview(sample));
        Assert.Equal(new string('x',320),item.Text);
    }
    [Fact]
    public void DesktopSendRequiresOriginalUnarchivedProjectThread()
    {
        string home=area.FullName;
        string good=Path.Combine(home,"sessions","2026","day","rollout-"+thread+".jsonl");
        JsonElement Read(string path,bool ephemeral=false,string parent="")=>Element(new {id=thread,path,cwd=home,ephemeral,attachedToThreadId=parent});
        Assert.True(CodexEngine.DesktopTarget(Read(good),thread,folder,home));
        Assert.False(CodexEngine.DesktopTarget(Read(good),Id(),folder,home));
        Assert.False(CodexEngine.DesktopTarget(Read(good.Replace("sessions","archived_sessions")),thread,folder,home));
        Assert.False(CodexEngine.DesktopTarget(Read(good),thread,folder with {Path=Path.Combine(home,"else")},home));
        Assert.False(CodexEngine.DesktopTarget(Read(good,true),thread,folder,home));
        Assert.False(CodexEngine.DesktopTarget(Read(good,false,Id()),thread,folder,home));
    }
    [Fact]
    public void FullAccessCannotBeRequestedByAnUntrustedOrDifferentPhone()
    {
        var device=new Trust(owner,"QA",now);
        var p=new Prefs{Paired=[device],Internet=true};
        Assert.False(CodexEngine.CanUseDesktop(p,owner));
        p=p with {Paired=[device with {DesktopChat=true}]};
        Assert.True(CodexEngine.CanUseDesktop(p,owner));Assert.False(CodexEngine.CanUseDesktop(p,owner,true));
        Assert.False(CodexEngine.CanUseDesktop(p,Id()));Assert.False(CodexEngine.CanUseDesktop(p,CodexEngine.WindowsOwner,true));
        p=p with {Paired=[device with {DesktopChat=true,Internet=true,Provisioned=true}]};
        Assert.True(CodexEngine.CanUseDesktop(p,owner,true));
        Assert.False(CodexEngine.CanUseDesktop(p with {Internet=false},owner,true));
        Assert.False(CodexEngine.CanUseDesktop(p with {Paired=[]},owner));
    }
    [Fact]
    public void JobsAreEncryptedScopedBoundedAndIdempotent()
    {
        var b=Open();var request=Id();var j=Add(b,request);Add(b,request);
        Assert.Equal(j,Assert.Single(Open().View(owner)));
        Assert.Empty(b.View(Id()));
        Assert.DoesNotContain("Nội dung tin mẫu",Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(area.FullName,"scheduled-messages.dat"))));
        Assert.Throws<InvalidOperationException>(()=>b.Cancel("other",j.Id,j.Revision));
        Assert.Throws<InvalidOperationException>(()=>b.Store(owner,folder,Id(),"other",now+60000,request,false));
        for(int i=1;i<MessageSchedule.Limit;i++)Add(b);
        Assert.Throws<InvalidOperationException>(()=>Add(b));
    }
    [Fact]
    public void OnlyTheLocalDashboardSeesAllDevicesAndPreservesRemoteRestrictions()
    {
        var b=Open();var remote=Add(b,remote:true);var other=Id();
        var second=b.Store(other,folder,thread,"second",now+120_000,Id(),false);
        b.Store(CodexEngine.WindowsOwner,folder,thread,"local",now+180_000,Id(),false);
        var visible=b.View(CodexEngine.WindowsOwner);
        Assert.Equal(3,visible.Length);Assert.Equal(remote,visible.First());
        Assert.Equal(remote,Assert.Single(b.View(owner)));Assert.Equal(second,Assert.Single(b.View(other)));
        var edited=b.Store(visible[0].Owner,folder,thread,"edited",now+120_000,Id(),false,remote.Id,remote.Revision);
        Assert.True(edited.Remote);Assert.Equal(owner,edited.Owner);Assert.Equal(edited,Assert.Single(b.View(owner)));
        b.Cancel(visible[1].Owner,second.Id,second.Revision);
        Assert.Empty(b.View(other));Assert.Equal(2,b.View(CodexEngine.WindowsOwner).Length);
    }
    [Fact]
    public void EditAndCancelUseRevisionAndOwnerEvenAfterReconnect()
    {
        var b=Open();var j=Add(b);
        var edit=b.Store(owner,folder,thread,"edited",now+120_000,Id(),false,j.Id,j.Revision);
        Assert.NotEqual(j.Revision,edit.Revision);
        Assert.Throws<InvalidOperationException>(()=>b.Cancel(owner,j.Id,j.Revision));
        Assert.Throws<InvalidOperationException>(()=>b.Store("other",folder,thread,"other",now+60000,Id(),false,j.Id,edit.Revision));
        now+=61_000;Assert.Empty(b.Ready());b.Cancel(owner,j.Id,edit.Revision);
        Assert.Empty(Open().View(owner));
    }
    [Fact]
    public void SuccessClearsTextAndConcurrentTicksHaveOnlyOneWinner()
    {
        var b=Open();var j=Add(b);Assert.Empty(b.Ready());now=j.Due;
        var result=new System.Collections.Concurrent.ConcurrentBag<MessageSchedule.Job>();
        Parallel.For(0,18,_=>{if(b.Claim(j,true) is {} claim)result.Add(claim);});
        var sending=Assert.Single(result);Assert.True(b.Sending(sending));Assert.Empty(b.Ready());
        Assert.Throws<InvalidOperationException>(()=>b.Cancel(owner,sending.Id,sending.Revision));
        b.Finish(sending,"accepted");
        var saved=Open();Assert.Empty(saved.View(owner));Assert.Empty(saved.View(CodexEngine.WindowsOwner));
        var receipt=Assert.Single(saved.Snapshot(owner).Confirmed);
        Assert.Equal("accepted",receipt.State);Assert.Equal(now,receipt.Changed);Assert.Empty(saved.Ready());
        Assert.Throws<InvalidOperationException>(()=>Add(saved,j.Id));
    }
    [Fact]
    public void CrashAfterClaimDoesNotResendAndReviewExpires()
    {
        var b=Open();var j=Add(b);now=j.Due;Assert.NotNull(b.Claim(j,true));
        b=Open();Assert.Empty(b.Ready());var row=Assert.Single(b.View(owner));Assert.Equal("review",row.State);
        Assert.Throws<InvalidOperationException>(()=>b.Store(owner,folder,thread,"x",now+8000,Id(),false,row.Id,row.Revision));
        now+=8L*86400_000;b.Prune();Assert.Empty(Open().View(owner));
    }
    [Fact]
    public void RevocationAndMissedDeadlineBlockDispatch()
    {
        var b=Open();var j=Add(b);now=j.Due+MessageSchedule.Grace+1;
        Assert.Null(b.Claim(j,true));Assert.Equal("expired",Assert.Single(b.View(owner)).State);
        var remote=Add(b,remote:true);var local=Add(b);
        b.Revoke(owner,true);Assert.DoesNotContain(b.View(owner),i=>i.Id==remote.Id);
        now=local.Due;Assert.Null(b.Claim(local,false));Assert.Empty(b.Ready());
        b.Revoke(owner);Assert.Empty(Open().View(owner));
    }
    [Fact]
    public void AccessIsCheckedAgainstSavedPathAndAutomaticFolderIdentity()
    {
        var b=Open();var j=Add(b);var p=new Prefs{Folders=[folder]};
        Assert.True(CodexEngine.MatchesProject(p,j));
        Assert.False(CodexEngine.MatchesProject(p,j with {Path=Path.Combine(folder.Path,"another")}));
        var auto=j with {Project=DesktopLibrary.FolderId(folder.Path)};
        Assert.True(CodexEngine.MatchesProject(new Prefs{Library=true},auto));
        Assert.False(CodexEngine.MatchesProject(new Prefs{Library=false},auto));
        b.Restrict(_=>false);Assert.Equal("blocked",Assert.Single(b.View(owner)).State);
    }
    [Fact]
    public void OneHeadPerChatPreservesTiesAndMissedTimersStillExpire()
    {
        var b=Open();var first=Add(b);var next=Add(b);
        var second=b.Store(owner,folder,Id(),"Other chat",first.Due,Id(),false);
        now=first.Due;
        Assert.Equal(new[]{first,second},b.Ready());
        b.Finish(b.Claim(first,true)!,"queued","row-1");
        Assert.Equal(new[]{next,second},b.Ready());
        b.Finish(b.Claim(second,true)!,"accepted");
        now=first.Due+MessageSchedule.Grace+1;
        Assert.Null(b.Claim(next,true));
        Assert.Equal("expired",Assert.Single(b.View(owner),j=>j.Id==next.Id).State);
        Assert.True(b.Queued(first.Id,"row-1"));Assert.Empty(b.Ready());
    }
    [Fact]
    public void AnEntireDeviceCanHaveTheSameDeadlineWithoutDroppingLaterChats()
    {
        var b=Open();
        var jobs=Enumerable.Range(0,MessageSchedule.Limit).Select(i=>b.Store(owner,folder,Id(),"timer "+i,now+6000,Id(),false)).ToArray();
        now+=6000;
        Assert.Equal(jobs,b.Ready());
        foreach(var job in b.Ready())b.Finish(b.Claim(job,true)!,"queued",Id());
        Assert.Empty(b.Ready());
        Assert.Equal(MessageSchedule.Limit,Open().View(owner).Count(j=>j.State=="queued"&&j.Text==""&&j.QueueId!=""));
    }
    [Fact]
    public void OnlyACompleteQueueOfExactScheduledReceiptsMayWake()
    {
        var b=Open();var first=Add(b);var second=Add(b);now=first.Due;
        b.Finish(b.Claim(first,true)!,"queued","q1","original-turn");
        b.Finish(b.Claim(second,true)!,"queued","q2");
        b=Open();var jobs=b.View(owner);
        object Row(string id,string client)=>new{id,clientUserMessageId=client};
        JsonElement Queue(params object[] data)=>Element(new{data});
        var a=Row("q1",first.Id);var z=Row("q2",second.Id);
        Assert.Equal(jobs[0],CodexEngine.ScheduledHead(thread,Queue(a,z),jobs));
        Assert.Equal(jobs[1],CodexEngine.ScheduledHead(thread,Queue(z,a),jobs));
        Assert.Null(CodexEngine.ScheduledHead(thread,Queue(),jobs));
        Assert.Null(CodexEngine.ScheduledHead(thread,Queue(a,a),jobs));
        Assert.Null(CodexEngine.ScheduledHead(thread,Queue(a,Row("manual",Id())),jobs));
        Assert.Null(CodexEngine.ScheduledHead(thread,Queue(a,Row("q2",first.Id)),jobs));
        Assert.Null(CodexEngine.ScheduledHead(thread,Queue(Row("q2",first.Id)),jobs));
        Assert.Null(CodexEngine.ScheduledHead(thread,Queue(a),[jobs[0] with{State="review"}]));
        Assert.Null(CodexEngine.ScheduledHead(thread,Queue(a),[jobs[0] with{QueueId=""}]));
        Assert.Null(CodexEngine.ScheduledHead(thread,Queue(a,z),[jobs[0],jobs[1] with{Project="other"}]));
        Assert.Null(CodexEngine.ScheduledHead(Id(),Queue(a),jobs));
        Assert.Null(CodexEngine.ScheduledHead(thread,Element(new{data=new[]{a},nextCursor="more"}),jobs));
        Assert.True(b.CheckReceipt(jobs[0],"steered"));
        Assert.False(b.Queued(first.Id,"q1"));Assert.False(b.CheckReceipt(jobs[0],"accepted"));
        b.Revoke(owner);
        Assert.Null(CodexEngine.ScheduledHead(thread,Queue(z),b.View(owner)));
    }
    [Fact]
    public void ManualReceiptIsVolatileAndDoesNotAcceptEditsOrUnrelatedRows()
    {
        var receipts=new QueuedInputs();
        var row=QueuedInputs.Direct(Id(),owner,folder,thread,false,"q1","turn-a",now);
        const string text="Bổ sung trên điện thoại";
        var proof=receipts.Track(row,Attachment.Input(default,text),false,9,true)!;
        JsonElement Item(string content,string key="q1",string? client=null)=>Element(new {id=key,clientUserMessageId=client??row.Id,input=Attachment.Input(default,content)});
        Assert.Equal("",proof.Row.Text);
        Assert.True(proof.Matches(Item(text)));
        Assert.False(proof.Matches(Item(text+"!")));
        Assert.False(proof.Matches(Item(text,"other")));
        Assert.False(proof.Matches(Item(text,client:Id())));
        Assert.False(proof.Matches(Element(new{id="q1",clientUserMessageId=row.Id,input=new object[]{new{type="text",text},new {type="localImage",path="demo"}}})));
        Assert.Empty(Open().View(owner));
        Assert.Null(new QueuedInputs().Find(row.Id));
        Assert.Same(proof,Assert.Single(receipts.Snapshot(now+91000,9)));
        Assert.Empty(receipts.Snapshot(now+QueuedInputs.Lifetime,9));
    }
    [Fact]
    public async Task LateSteerCanOnlyClaimTheButtonOnceEvenWhenChecksOverlap()
    {
        var inputs=new QueuedInputs();
        var row=QueuedInputs.Direct(Id(),owner,folder,thread,false,"q1","turn-a",now);
        var proof=inputs.Track(row,Attachment.Input(default,"test"),false,9,true)!;
        Assert.True(proof.CanSteer);
        var attempts=await Task.WhenAll(Enumerable.Range(0,32).Select(_=>Task.Run(proof.Reserve)));
        Assert.Single(attempts,b=>b);
        Assert.False(proof.CanSteer);
        Assert.Null(inputs.Track(row,Attachment.Input(default,"test"),false,9,true));
        Assert.Empty(inputs.Snapshot(now+1,10));
        var idle=inputs.Track(row with {ExpectedTurn=""},Attachment.Input(default,"idle"),false,10,true)!;
        Assert.False(idle.CanSteer);
        Assert.False(idle.Reserve());
        inputs.Revoke(owner,true);
        Assert.Same(idle,inputs.Find(row.Id));
        inputs.Revoke(owner,false);
        Assert.Null(inputs.Find(row.Id));
    }
    [Fact]
    public void TwoKnownQueueRowsMayProgressButUnknownRowsAndReusedIdsCannot()
    {
        var a=QueuedInputs.Direct(Id(),owner,folder,thread,false,"one","turn",now);
        var b=QueuedInputs.Direct(Id(),owner,folder,thread,false,"two","turn",now+25);
        JsonElement List(params MessageSchedule.Job[] jobs)=>Element(new{data=jobs.Select(j=>new{id=j.QueueId,clientUserMessageId=j.Id})});
        Assert.Equal(a,CodexEngine.ScheduledHead(thread,List(a,b),[a,b]));
        Assert.Equal(b,CodexEngine.ScheduledHead(thread,List(b),[b]));
        Assert.Null(CodexEngine.ScheduledHead(thread,List(a,b),[a]));
        Assert.Null(CodexEngine.ScheduledHead(thread,List(a,b),[a,a,b]));
        Assert.Null(CodexEngine.ScheduledHead(thread,List(a,b with {QueueId=a.QueueId}),[a,b]));
        Assert.False(CodexWindow.CanPress(0));
    }
    [Fact]
    public void LostQueueReplyCanOnlyRecoverOneUnchangedTextSubmission()
    {
        var b=Open();var j=Add(b);now=j.Due;
        var sending=b.Claim(j,true)!;
        object Row(string client,params object[] input)=>new{id="native",clientUserMessageId=client,input};
        var text=new{type="text",text=j.Text};
        var right=Row(j.Id,text);
        string Recover(params object[] data)=>CodexEngine.RecoverTimerId(Element(new{data}),sending);
        Assert.Equal("native",Recover(right));
        Assert.Equal("",Recover(Row(Id(),text)));
        Assert.Equal("",Recover(Row(j.Id,new{type="text",text="changed"})));
        Assert.Equal("",Recover(Row(j.Id,new{type="image",text=j.Text})));
        Assert.Equal("",Recover(Row(j.Id,text,text)));
        Assert.Equal("",Recover(right,right));
        Assert.Equal("",CodexEngine.RecoverTimerId(Element(new{data=new[]{right},nextCursor="more"}),sending));
        Assert.Equal("",CodexEngine.RecoverTimerId(Element(new{data=new[]{right}}),j));
        b.Finish(sending,"queued","native");
        b.Revoke(owner);Assert.False(b.Queued(j.Id,"native"));
    }
    [Fact]
    public async Task SlowOrFailedDispatchDoesNotBlockAnotherChatOrPermitTwoWriters()
    {
        var lanes=new ScheduleLanes(2);
        var held=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fast=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Assert.True(lanes.TryRun("held",()=>held.Task));
        Assert.False(lanes.TryRun("held",()=>Task.CompletedTask));
        Assert.True(lanes.TryRun("fast",()=>{fast.TrySetResult();throw new IOException();}));
        await fast.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(lanes.Any);
        held.SetResult();
        for(int i=0;i<100&&lanes.Any;i++)await Task.Delay(10);
        Assert.False(lanes.Any);
        Assert.True(lanes.TryRun("fast",()=>Task.CompletedTask));
    }
    [Fact]
    public async Task DifferentChatsRunIndependentlyButTheSameChatIsOrdered()
    {
        var gate=new ChatOperations();
        using var first=await gate.Enter("A");
        var second=gate.Enter("a");
        Assert.False(second.IsCompleted);
        using var other=await gate.Enter("B").WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(gate.Busy);
        first.Dispose();
        using var next=await second.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(gate.Busy);
        other.Dispose();next.Dispose();
        Assert.False(gate.Busy);
    }

    [Fact]
    public async Task ProjectChangesFenceOlderAndNewerChatWritesIncludingCancelledWaiters()
    {
        var gate=new ChatOperations();
        using var a=await gate.Enter("A");using var b=await gate.Enter("B");
        using var stop=new CancellationTokenSource();
        var cancelled=gate.Enter("A",stop.Token);
        var earlier=gate.Enter("A");
        var update=gate.Enter();
        var later=gate.Enter("C");
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>cancelled);
        Assert.False(earlier.IsCompleted);Assert.False(update.IsCompleted);Assert.False(later.IsCompleted);
        a.Dispose();
        using(var held=await earlier.WaitAsync(TimeSpan.FromSeconds(2))){
            b.Dispose();Assert.False(update.IsCompleted);
        }
        using(var guard=await update.WaitAsync(TimeSpan.FromSeconds(2)))Assert.False(later.IsCompleted);
        using(var last=await later.WaitAsync(TimeSpan.FromSeconds(2)))Assert.True(gate.Busy);
        Assert.False(gate.Busy);
    }

    [Fact]
    public async Task ACancelledAccessChangeStillRespectsThePreviousWrite()
    {
        var gate=new ChatOperations();
        using var first=await gate.Enter("A");
        using var stop=new CancellationTokenSource();
        var update=gate.Enter("",stop.Token);
        var after=gate.Enter("other");
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>update);
        Assert.False(after.IsCompleted);
        first.Dispose();
        using var granted=await after.WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void IdleScheduleSleepsUntilSignalledAndChecksNearDeadlinesPrecisely()
    {
        var book=Open();
        Assert.Equal(30000,book.NextCheck());
        var j=Add(book);
        Assert.Equal(1000,book.NextCheck());
        now=j.Due-110;
        Assert.Equal(110,book.NextCheck());
        now=j.Due;
        Assert.Equal(50,book.NextCheck());
        book.Cancel(owner,j.Id,j.Revision);
        Assert.Equal(30000,book.NextCheck());
    }

    [Fact]
    public void ValidateTimeAndTextBeforeScheduling()
    {
        Assert.Throws<InvalidOperationException>(()=>MessageSchedule.Validate(now,now+4999,"x"));
        Assert.Throws<InvalidOperationException>(()=>MessageSchedule.Validate(now,long.MaxValue,"x"));
        Assert.Throws<InvalidOperationException>(()=>MessageSchedule.Validate(now,now+60000," \t"));
        Assert.Throws<InvalidOperationException>(()=>MessageSchedule.Validate(now,now+60000,new string('x',12001)));
        MessageSchedule.Validate(now,now+5000,"x");
    }
    [Theory]
    [InlineData("steered")]
    [InlineData("accepted")]
    public void CompletedTimersLeaveNoJobOrChatReference(string state)
    {
        var b=Open();var j=Add(b,remote:true);var other=Id();
        now=j.Due;b.Finish(b.Claim(j,true)!,state);b=Open();
        Assert.Empty(b.View(owner));Assert.Empty(b.View(CodexEngine.WindowsOwner));
        Assert.False(b.HasPending(thread));Assert.Empty(b.Snapshot(other).Confirmed);
        var receipt=Assert.Single(b.Snapshot(owner).Confirmed);
        Assert.Equal(j.Id,receipt.Id);Assert.Equal(state,receipt.State);Assert.Equal(j.Due,receipt.Due);
        string persisted=Encoding.UTF8.GetString(Storage.Load(Path.Combine(area.FullName,"scheduled-messages.dat")));
        Assert.DoesNotContain(thread,persisted);Assert.DoesNotContain(folder.Path,persisted);
        Assert.DoesNotContain("\"text\"",persisted);Assert.DoesNotContain("\"project\"",persisted);
        Assert.Throws<InvalidOperationException>(()=>b.Cancel(owner,j.Id,j.Revision));
        b.Revoke(other);Assert.Single(b.Snapshot(owner).Confirmed);
        b.Revoke(owner,true);Assert.Empty(Open().Snapshot(owner).Confirmed);
    }
    [Fact]
    public void UpgradeClearsOnlySuccessfulJobsAndDoesNotGenerateRetroactiveAlerts()
    {
        var b=Open();var j=Add(b);
        var states=new[]{"accepted","steered","queued","review","blocked","expired","waiting","sending"};
        var old=states.Select(state=>j with{Id=Id(),State=state}).ToArray();
        var path=Path.Combine(area.FullName,"scheduled-messages.dat");
        Storage.Save(path,Json.Bytes(old));
        b=Open();
        Assert.Equal(new[]{"queued","review","blocked","expired","waiting","review"},b.View(owner).Select(x=>x.State));
        Assert.Empty(b.Snapshot(owner).Confirmed);Assert.Empty(Open().Snapshot(owner).Confirmed);
        Assert.DoesNotContain(Open().View(owner),x=>x.State is "accepted" or "steered");
        using var json=JsonDocument.Parse(Storage.Load(path));
        Assert.Equal(2,json.RootElement.Num("schema"));
        Assert.Equal(6,json.RootElement.Values("jobs").Count());
        Assert.DoesNotContain(json.RootElement.Values("jobs"),r=>r.Str("id")==old[0].Id||r.Str("id")==old[1].Id);
    }
    [Fact]
    public void ContentFreeConfirmationsAreBoundedAndNeverTreatedAsPending()
    {
        var b=Open();var other=Id();
        for(int i=0;i<30;i++){
            var j=Add(b);now=j.Due;b.Finish(b.Claim(j,true)!,"steered");
        }
        var separate=b.Store(other,folder,thread,"test",now+8000,Id(),false);
        now=separate.Due;b.Finish(b.Claim(separate,true)!,"accepted");b=Open();
        Assert.Empty(b.View(CodexEngine.WindowsOwner));
        Assert.Equal(24,b.Snapshot(owner).Confirmed.Length);Assert.Single(b.Snapshot(other).Confirmed);
        Assert.Equal(25,b.Snapshot(CodexEngine.WindowsOwner).Confirmed.Length);
        now+=8L*86400_000;b.Prune();Assert.Empty(Open().Snapshot(CodexEngine.WindowsOwner).Confirmed);
    }
    public void Dispose()
    {
        if(area.FullName.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)&&area.Name.StartsWith("umi-delivery-")&&area.LinkTarget==null)
            area.Delete(true);
    }
}
