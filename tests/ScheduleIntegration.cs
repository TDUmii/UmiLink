using System.Collections.Concurrent;
using UmiLink;
using Xunit.Abstractions;

namespace UmiLink.Tests;

// Run through tests/schedule-codex.mjs. Never use a developer's chat library
// or a live model provider for a test that creates and submits real turns.
public sealed class ScheduleIntegration(ITestOutputHelper log)
{
    private sealed class FixtureFactAttribute:FactAttribute
    {
        public FixtureFactAttribute()
        {
            if(Environment.GetEnvironmentVariable("UMI_TEST_SCHEDULE")!="local")
                Skip="Run node tests/schedule-codex.mjs with Codex installed.";
        }
    }
    private static JsonElement El(object o)=>JsonSerializer.SerializeToElement(o,Json.Options);
    private static string Id()=>Guid.NewGuid().ToString();

    private async Task OwnedQuestion(Storage storage,Folder f,string phone,string id,string dir)
    {
        using var engine=new CodexEngine(storage){SteerOnDesktop=(_,_,_,_,_)=>false};
        engine.DesktopMonitoring=()=>false;
        await engine.Start();
        async Task<JsonElement> Request(object o){
            JsonElement reply=default;
            await engine.Handle(El(o),r=>reply=El(r),()=>true,phone);
            Assert.NotEqual("error",reply.Str("kind"));
            return reply;
        }
        string first=Id(),second=Id();
        Assert.True((await Request(new{op="send",rid=first,thread=id,project=f.Id,desktop=true,followUp=true,text="ask-me"})).Is("queued"));
        for(int i=0;i<200&&!El(engine.State()).Values("pending").Any();i++)await Task.Delay(110);
        var state=El(engine.State());
        string ticket=Assert.Single(state.Values("pending")).Str("ticket");
        string turn=Assert.Single(state.Values("active")).Str("turn");
        Assert.NotEmpty(ticket);Assert.NotEmpty(turn);
        // Simulate a phone that has not received the active-writer update.
        var extra=await Request(new{op="send",rid=second,thread=id,project=f.Id,desktop=true,followUp=true,queueIfBusy=true,text="held-extra"});
        Assert.Equal("accepted",extra.Str("kind"));Assert.True(extra.Is("steer"));
        Assert.Equal(ticket,Assert.Single(El(engine.State()).Values("pending")).Str("ticket"));
        using var reader=new CodexRpc();
        await reader.Start(dir);
        Assert.Empty((await reader.Request("thread/queue/list",new{threadId=id})).Values("data"));
        var replyId=Id();
        var decision=new{op="decision",thread=id,project=f.Id,ticket,rid=replyId,accept=true,answers=new{choice="Tím"}};
        // Use two real, independently authenticated TLS sessions on loopback.
        // Discard the original reply by dropping the first socket after commit.
        using var handset=new Storage(Path.Combine(storage.Dir,"handset"));
        string secret=InternetProof.NewKey();
        storage.Change(p=>p with{Internet=true,Paired=[..p.Paired,new Trust(handset.Key,"Receiver",Json.Now,
            Internet:true,Provisioned:true,InternetKey:secret,DesktopChat:true)]});
        using var server=new LinkServer(storage,engine,transport:new PairAndRemoteTests.Route());
        async Task Connect(PairAndRemoteTests.Connection link){
            await link.Open(server,handset,storage,"remote");
            await link.Send(new{op="connect",host=server.Id,controls=true,boundInternet=true});
            string nonce=(await link.Next("remoteProof")).Str("nonce");
            await link.Send(new{op="remoteProof",proof=PairAndRemoteTests.Proof(secret,storage.Key,handset.Key,nonce)});
            Assert.Equal("remote",(await link.Next("welcome")).Str("via"));
            Assert.True((await link.Next("state")).Is("deliveryReceipts"));
            await link.Next("controls");
        }
        var committed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.Broadcast+=packet=>{
            var state=El(packet);
            if(state.Str("kind")=="state"&&!state.Values("pending").Any(q=>q.Str("ticket")==ticket))committed.TrySetResult();
        };
        using(var original=new PairAndRemoteTests.Connection()){
            await Connect(original);await original.Send(decision);
            await committed.Task.WaitAsync(TimeSpan.FromSeconds(8));
        }
        using(var replacement=new PairAndRemoteTests.Connection()){
            await Connect(replacement);
            var status=new{op="deliveryStatus",rid=Id(),operation="decision",client=replyId,thread=id,project=f.Id,ticket};
            await replacement.Send(status);
            var received=await replacement.Next("decisionAck");
            Assert.Equal(replyId,received.Str("rid"));Assert.Equal(ticket,received.Str("ticket"));Assert.True(received.Is("accepted"));
            await replacement.Send(decision);
            Assert.Equal(replyId,(await replacement.Next("decisionAck")).Str("rid"));
            Assert.Equal("unknown",(await Request(status)).Str("state")); // other paired device
            await replacement.Send(new{op="deliveryStatus",rid=Id(),operation="decision",client=replyId,thread=id,project=f.Id,ticket=Id()});
            Assert.Equal("unknown",(await replacement.Next("deliveryState")).Str("state"));
        }
        log.WriteLine("Reauthenticated after a lost answer receipt. Only the same device and question recovered it.");
        for(int i=0;i<250&&(engine.ActiveCount!=0||engine.Delivering);i++)await Task.Delay(110);
        Assert.False(engine.Delivering);Assert.Equal(0,engine.ActiveCount);
        var history=await reader.Request("thread/turns/list",new{threadId=id,limit=10,itemsView="full",sortDirection="asc"});
        Assert.Equal(2,history.Values("data").Count());Assert.Equal(turn,CodexEngine.ReceiptTurn(history,first));
        Assert.Equal(turn,CodexEngine.ReceiptTurn(history,second));
        Assert.Empty((await reader.Request("thread/queue/list",new{threadId=id})).Values("data"));
        log.WriteLine("Extra input accepted before answering, same original turn, question preserved and queue empty.");
    }

    private async Task ParallelInputs(Storage storage,Folder folder,string phone,string source,string dir,bool firstTurn)
    {
        int clicks=0,finished=0,ownerDone=0;
        using var engine=new CodexEngine(storage){SteerOnDesktop=(_,_,_,_,_)=>{Interlocked.Increment(ref clicks);return false;}};
        engine.DesktopMonitoring=()=>false;
        engine.Broadcast+=o=>{var packet=El(o);if(packet.Str("kind")=="done"&&packet.Str("status")=="completed")Interlocked.Increment(ref finished);};
        await engine.Start();
        Assert.True(El(engine.State()).Is("parallelChats"));
        using var owner=new CodexRpc();
        var question=new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        owner.Event+=(method,data,request)=>{
            if(method=="item/tool/requestUserInput")question.TrySetResult(request.Clone());
            if(method=="turn/completed")Interlocked.Increment(ref ownerDone);
        };
        await owner.Start(dir);
        if(firstTurn){
            var fresh=await owner.Request("thread/start",new{cwd=dir,sandbox="read-only",approvalPolicy="on-request"});
            source=fresh.Get("thread").Str("id");
        }else await owner.Request("thread/resume",new{threadId=source,excludeTurns=true,config=new Dictionary<string,bool>{{"features.default_mode_request_user_input",true}}});
        await owner.Request("turn/start",new{threadId=source,clientUserMessageId=Id(),input=Attachment.Input(default,"fixture-question")});
        await question.Task.WaitAsync(TimeSpan.FromSeconds(20));
        async Task<JsonElement> Request(object command,string? device=null){
            JsonElement answer=default;
            await engine.Handle(El(command),o=>answer=El(o),()=>true,device??phone);
            return answer;
        }
        var project=folder.Id;
        var bad=await Request(new{op="send",rid=Id(),thread=source,project,desktop=true,parallel=true,text="no-access"},Id());
        Assert.Equal("error",bad.Str("kind"));
        async Task<string> Launch(int i){
            var rid=Id();
            var command=new{op="send",rid,thread=source,project,desktop=true,parallel=i==0,parallelIfBusy=true,text="independent-"+i};
            var reply=await Request(command);
            if(reply.Str("kind")=="error")log.WriteLine("Unexpected failure {0}",reply.Str("message"));
            Assert.Equal("accepted",reply.Str("kind"));
            Assert.True(reply.Is("parallel"));Assert.Equal(!firstTurn,reply.Is("inherited"));
            Assert.False(reply.Is("queued"));Assert.NotEqual(source,reply.Str("thread"));
            Assert.NotEmpty(reply.Str("thread"));
            var lookup=new{op="deliveryStatus",rid=Id(),operation="send",client=rid,thread=source,project};
            var ack=await Request(lookup);
            Assert.Equal("accepted",ack.Str("kind"));Assert.True(ack.Is("parallel"));
            Assert.Equal(reply.Str("thread"),ack.Str("thread"));
            Assert.Equal("unknown",(await Request(lookup,Id())).Str("state"));
            Assert.Equal(reply.Str("thread"),(await Request(command)).Str("thread"));
            return reply.Str("thread");
        }
        var ids=await Task.WhenAll(Launch(0),Launch(1));
        Assert.NotEqual(ids[0],ids[1]);
        for(int i=0;i<230&&(Volatile.Read(ref finished)<2||engine.ActiveCount!=0);i++)await Task.Delay(90);
        Assert.Equal(2,Volatile.Read(ref finished));Assert.Equal(0,Volatile.Read(ref ownerDone));Assert.Equal(0,Volatile.Read(ref clicks));
        Assert.Empty((await owner.Request("thread/queue/list",new{threadId=source})).Values("data"));
        foreach(var id in ids){
            var turns=await owner.Request("thread/turns/list",new{threadId=id,limit=6,itemsView="full"});
            Assert.Equal(firstTurn?1:2,turns.Values("data").Count());
            Assert.All(turns.Values("data"),turn=>Assert.Equal("completed",turn.Str("status")));
        }
        await owner.Reply(await question.Task,new{answers=new{choice=new{answers=new[]{"Tím"}}}});
        for(int i=0;i<150&&Volatile.Read(ref ownerDone)==0;i++)await Task.Delay(100);
        Assert.Equal(1,Volatile.Read(ref ownerDone));
        Assert.Empty(storage.Current.Own);
        log.WriteLine("Two independent inputs completed before answering. Inherited prior turns: {0}. No retries or Desktop clicks. Original queue empty.",!firstTurn);
    }

    private async Task DirectInputs(Storage storage,Folder folder,string phone,List<string> ids,string dir,bool ask,bool burst)
    {
        var checks=new ConcurrentQueue<(string Text,long At)>();
        int explicitChecks=0;
        using var engine=new CodexEngine(storage){SteerOnDesktop=(_,text,allowed,_,confirmed)=>{
            if(confirmed)Interlocked.Increment(ref explicitChecks);
            if(allowed())checks.Enqueue((text,Json.Now));
            return false; // The Desktop control is not visible yet.
        }};
        engine.DesktopMonitoring=()=>false;
        int done=0,ownerDone=0;
        engine.Broadcast+=o=>{var e=El(o);if(e.Str("kind")=="done"&&e.Str("status")=="completed")Interlocked.Increment(ref done);};
        await engine.Start();
        Assert.Equal("ready",El(engine.State()).Str("status"));
        using var owner=new CodexRpc();
        var question=new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        if(ask){
            owner.Event+=(method,data,request)=>{
                if(method=="turn/completed"&&data.Get("turn").Str("status")=="completed")Interlocked.Increment(ref ownerDone);
                if(method=="item/tool/requestUserInput"&&data.Str("threadId")==ids[0]&&data.Values("questions").First().Str("id")=="choice")
                    question.TrySetResult(request.Clone());
            };
            await owner.Start(dir);
            await owner.Request("thread/resume",new{threadId=ids[0],excludeTurns=true,config=new Dictionary<string,bool>{{"features.default_mode_request_user_input",true}}});
            await owner.Request("turn/start",new{threadId=ids[0],input=Attachment.Input(default,"fixture-question"),clientUserMessageId=Id()});
            await question.Task.WaitAsync(TimeSpan.FromSeconds(20));
        }
        var jobs=(ask?ids.Prepend(ids[0]):ids.AsEnumerable()).Select(id=>(Thread:id,Client:Id())).ToList();
        var ack=new ConcurrentQueue<long>();
        var started=new ConcurrentDictionary<string,long>();
        long start=Json.Now;
        engine.Broadcast+=o=>{
            var e=El(o);
            if(e.Str("kind")=="state")foreach(var run in e.Values("active"))started.TryAdd(run.Str("thread"),Json.Now-start);
        };
        async Task Submit(int index){
            var (id,client)=jobs[index];
            var received=new ConcurrentQueue<JsonElement>();
            await engine.Handle(El(new{op=ask&&id==ids[0]?"steer":"send",rid=client,thread=id,project=folder.Id,
                desktop=true,followUp=true,queueIfBusy=true,text="manual-followup-"+index}),o=>received.Enqueue(El(o)),()=>true,phone);
            Assert.DoesNotContain(received,e=>e.Str("kind")=="error");
            Assert.Contains(received,e=>e.Str("kind")=="accepted"&&e.Str("rid")==client&&e.Str("thread")==id);
            ack.Enqueue(Json.Now-start);
        }
        if(burst)await Task.WhenAll(Enumerable.Range(0,jobs.Count).Select(Submit));
        else for(int i=0;i<jobs.Count;i++)await Submit(i);
        log.WriteLine("Manual confirmations (ms): {0}",string.Join(", ",ack.Order()));
        int free=ids.Count-(ask?1:0);
        for(int i=0;i<450&&(Volatile.Read(ref done)<free||engine.ActiveCount>0||ask&&Json.Now-start<3400);i++)await Task.Delay(120);
        log.WriteLine("Idle chat starts (ms): {0}",string.Join(", ",started.Values.Order()));
        Assert.Equal(free,Volatile.Read(ref done));
        if(ask){
            var list=await owner.Request("thread/queue/list",new{threadId=ids[0]});
            Assert.Equal(jobs.Take(2).Select(j=>j.Client),list.Values("data").Select(j=>j.Str("clientUserMessageId")));
            Assert.Equal(0,Volatile.Read(ref ownerDone));
            Assert.Contains(checks,c=>c.Text=="manual-followup-0"&&c.At-start>2400);
            Assert.DoesNotContain(checks,c=>c.Text=="manual-followup-1");
            JsonElement view=default;
            await engine.Handle(El(new{op="read",thread=ids[0],project=folder.Id,rid=Id(),desktopQueue=true}),
                p=>view=El(p),()=>true,phone);
            Assert.Equal("history",view.Str("kind"));
            Assert.Equal(2,view.Values("queue").Count());
            Assert.True(view.Get("queue")[0].Is("canSteer"));
            Assert.False(view.Get("queue")[1].Is("canSteer"));
            async Task<JsonElement> Try(string target,bool confirmed){
                JsonElement response=default;
                await engine.Handle(El(new{op="steerQueued",thread=ids[0],project=folder.Id,client=target,rid=Id(),confirmed}),
                    p=>response=El(p),()=>true,phone);
                return response;
            }
            Assert.Equal("error",(await Try(jobs[0].Client,false)).Str("kind"));
            Assert.Equal("error",(await Try(Id(),true)).Str("kind"));
            Assert.Equal("review",(await Try(jobs[1].Client,true)).Str("result"));
            Assert.Equal(0,Volatile.Read(ref explicitChecks));
            Assert.Equal("queued",(await Try(jobs[0].Client,true)).Str("result"));
            Assert.Equal(1,Volatile.Read(ref explicitChecks));
            Assert.Equal(0,Volatile.Read(ref ownerDone));
            log.WriteLine("{0} idle chats completed before answering. Two messages remained in order. Head checked {1} times.",free,checks.Count);
            await owner.Reply(await question.Task,new{answers=new{choice=new{answers=new[]{"Tím"}}}});
            for(int i=0;i<350&&Volatile.Read(ref ownerDone)<3;i++)await Task.Delay(120);
            Assert.Equal(3,Volatile.Read(ref ownerDone));
            owner.Dispose();
        }
        for(int i=0;i<130&&(engine.ActiveCount>0||engine.Delivering);i++)await Task.Delay(120);
        Assert.False(engine.Delivering);Assert.Equal(0,engine.ActiveCount);
        Assert.Empty(storage.Current.Own);
        using var observer=new CodexRpc();
        await observer.Start(dir);
        foreach(var group in jobs.GroupBy(j=>j.Thread)){
            string id=group.Key;
            var queue=await observer.Request("thread/queue/list",new{threadId=id});
            Assert.Empty(queue.Values("data"));
            var history=await observer.Request("thread/turns/list",new{threadId=id,limit=32,itemsView="full",sortDirection="asc"});
            int prior=ask&&id==ids[0]?2:1;
            var rows=history.Values("data").ToArray();
            Assert.Equal(prior+group.Count(),rows.Length);
            Assert.All(rows,t=>Assert.Equal("completed",t.Str("status")));
            foreach(var (_,client) in group){
                Assert.Equal(rows[prior++].Str("id"),CodexEngine.ReceiptTurn(history,client));
                Assert.Single(rows.SelectMany(t=>t.Values("items")),i=>i.Str("clientId")==client);
            }
        }
        var ledger=new MessageSchedule(storage.Dir).Snapshot(CodexEngine.WindowsOwner);
        Assert.Empty(ledger.Rows);Assert.Empty(ledger.Confirmed);
        log.WriteLine("Confirmed {0} distinct manual inputs, no queue entries, duplicate turns or alarm records.",jobs.Count);
    }

    private async Task DesktopFirst(Storage storage,Folder folder,string phone,List<string> ids,string dir)
    {
        storage.Change(p=>p with{DesktopFirst=true});
        using var desktop=new CodexRpc();
        using var reader=new CodexRpc();
        await desktop.Start(dir);
        await reader.Start(dir);
        var opens=new ConcurrentBag<string>();
        var desktopStarts=new ConcurrentBag<string>();
        var localStarts=new ConcurrentDictionary<string,byte>();
        var finished=new ConcurrentBag<string>();
        desktop.Event+=(method,p,_)=>{
            if(method=="turn/started")desktopStarts.Add(p.Str("threadId"));
            if(method=="turn/completed"&&p.Get("turn").Str("status")=="completed")finished.Add(p.Str("threadId"));
        };
        using var engine=new CodexEngine(storage){OpenDesktopThread=async (id,allowed)=>{
            if(!allowed())return false;
            opens.Add(id);
            if(id==ids[1])return false; // unavailable
            if(id==ids[2])return true;  // launch accepted, no consumer
            await Task.Delay(320);
            var loaded=await desktop.Request("thread/resume",new{threadId=id,excludeTurns=true});
            return loaded.Get("thread").Str("id")==id;
        },SteerOnDesktop=(_,_,_,_,_)=>false};
        engine.Broadcast+=o=>{
            var e=El(o);
            if(e.Str("kind")=="state")foreach(var run in e.Values("active"))localStarts.TryAdd(run.Str("thread"),0);
            if(e.Str("kind")=="done"&&e.Str("status")=="completed")finished.Add(e.Str("thread"));
        };
        await engine.Start();
        Assert.True(El(engine.State()).Is("desktopFirst"));
        var submitted=new List<(string Thread,string Client)>();
        async Task<string> Submit(string id,bool parallel=false)
        {
            string client=Id();
            var command=El(new{op="send",thread=id,project=folder.Id,rid=client,desktop=true,parallel,text="test-desktop-"+client});
            JsonElement reply=default;
            await engine.Handle(command,o=>reply=El(o),()=>true,phone);
            Assert.Equal("accepted",reply.Str("kind"));
            var target=reply.Str("thread");
            Assert.Equal(parallel,reply.Is("parallel"));
            if(parallel||id=="")Assert.NotEqual(id,target);
            else Assert.Equal(id,target);
            await engine.Handle(command,o=>reply=El(o),()=>true,phone);
            Assert.Equal(target,reply.Str("thread"));
            submitted.Add((target,client));
            return target;
        }
        await Submit(ids[0]);
        for(int i=0;i<100&&!desktopStarts.Contains(ids[0]);i++)await Task.Delay(65);
        Assert.Contains(ids[0],desktopStarts);
        var child=await Submit(ids[0],true);
        var fresh=await Submit("");
        await Submit(ids[1]);
        await Submit(ids[2]);
        for(int i=0;i<280&&(finished.Count!=5||engine.ActiveCount>0||engine.Delivering);i++)await Task.Delay(100);
        Assert.Equal(5,finished.Count);
        Assert.Equal(5,opens.Count);
        Assert.Equal(new[]{ids[0],child,fresh}.Order(),desktopStarts.Order());
        // With a warm Desktop the queue can disappear before the watcher
        // sees it. The new submission must still reveal the chosen chat once.
        await Submit(ids[0]);
        for(int i=0;i<120&&(finished.Count!=6||opens.Count!=6||engine.Delivering);i++)await Task.Delay(100);
        Assert.Equal(6,finished.Count);Assert.Equal(6,opens.Count);
        Assert.Equal(2,desktopStarts.Count(id=>id==ids[0]));
        Assert.Equal(new[]{ids[1],ids[2]}.Order(),localStarts.Keys.Order());
        Assert.Equal(0,engine.ActiveCount);
        Assert.False(engine.Delivering);
        var expected=new List<(string Thread,string Turn)>();
        foreach(var (id,client) in submitted){
            Assert.Equal(id==ids[0]?2:1,opens.Count(x=>x==id));
            var history=await reader.Request("thread/turns/list",new{threadId=id,limit=10,itemsView="full"});
            Assert.Single(history.Values("data").SelectMany(x=>x.Values("items")),i=>i.Str("clientId")==client);
            var turn=CodexEngine.ReceiptTurn(history,client);
            Assert.NotEmpty(turn);
            expected.Add((id,turn));
            Assert.Empty((await reader.Request("thread/queue/list",new{threadId=id})).Values("data"));
        }
        (string Thread,string Turn)[] Reported()=>El(engine.State()).Get("completions").Values("items")
            .Select(i=>(i.Str("thread"),i.Str("turn"))).ToArray();
        for(int i=0;i<120&&Reported().Length<expected.Count;i++)await Task.Delay(100);
        var alerts=Reported();
        log.WriteLine("Confirmed completions for {0} of 4 Desktop and {1} of 2 fallback submissions.",
            alerts.Count(x=>desktopStarts.Contains(x.Thread)),alerts.Count(x=>localStarts.ContainsKey(x.Thread)));
        Assert.Equal(expected.Order(),alerts.Order());
        log.WriteLine("Desktop owned original, warm, new and parallel chats. Two background fallbacks. Six unique messages, no resubmission.");
    }

    private async Task ReturnToDesktop(Storage storage,Folder folder,string phone,List<string> ids,string dir)
    {
        storage.Change(p=>p with{DesktopFirst=true});
        using var desktop=new CodexRpc();
        await desktop.Start(dir);
        var opened=new ConcurrentQueue<string>();
        var failed=new ConcurrentQueue<string>();
        var final=new ConcurrentDictionary<string,string>();
        using var engine=new CodexEngine(storage){OpenDesktopThread=async (id,allowed)=>{
            if(!allowed())return false;
            var result=await desktop.Request("thread/resume",new{threadId=id,excludeTurns=true});
            if(result.Get("thread").Str("id")!=id)return false;
            opened.Enqueue(id);return true;
        },SteerOnDesktop=(_,_,_,_,_)=>false};
        engine.DesktopNotice+=failed.Enqueue;
        engine.Broadcast+=o=>{
            var e=El(o);
            if(e.Str("kind")=="done")final[e.Str("thread")]=e.Str("status");
        };
        await engine.Start();
        var project=folder.Id;
        var clients=new Dictionary<string,string>();
        foreach(var id in ids){
            var client=clients[id]=Id();
            JsonElement answer=default;
            await engine.Handle(El(new{op="send",rid=client,project,thread=id,desktop=true,background=true,text="handoff-test"}),
                o=>answer=El(o),()=>true,phone);
            Assert.Equal("accepted",answer.Str("kind"));
        }
        for(int i=0;i<100&&El(engine.State()).Values("active").Count()<3;i++)await Task.Delay(50);
        var turns=El(engine.State()).Values("active").ToDictionary(t=>t.Str("thread"),t=>t.Str("turn"));
        Assert.Equal(3,turns.Count);
        Assert.Empty(opened);
        // This is the original failure. An independent Desktop app-server
        // cannot resume the thread while Umi Link owns the live turn.
        var locked=await Assert.ThrowsAsync<InvalidOperationException>(()=>desktop.Request("thread/resume",new{threadId=ids[0],excludeTurns=true}));
        Assert.Contains("active writer",locked.Message,StringComparison.OrdinalIgnoreCase);
        JsonElement Command(int n,string action,string? turn=null,bool confirmed=false)=>El(new{
            op="openCodex",thread=ids[n],project,action,expectedTurnId=turn??turns[ids[n]],confirmed});
        await Assert.ThrowsAsync<InvalidOperationException>(()=>engine.OpenFromWindows(Command(0,"interrupt",Id(),true)));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>engine.OpenFromWindows(Command(0,"interrupt")));
        JsonElement denied=default;
        await engine.Handle(Command(0,"after"),o=>denied=El(o),()=>true,phone);
        Assert.Equal("error",denied.Str("kind"));
        await engine.Handle(El(new{op="stop",thread=ids[1],project,expectedTurnId=Id()}),o=>denied=El(o),()=>true,phone);
        Assert.Contains("Lượt đã thay đổi",denied.Str("message"));
        Assert.Empty(El(engine.State()).Values("openingAfter"));
        await engine.OpenFromWindows(Command(0,"after"));
        await engine.OpenFromWindows(Command(1,"after"));
        await engine.OpenFromWindows(Command(1,"cancel"));
        Assert.Equal(ids[0],Assert.Single(El(engine.State()).Values("openingAfter")).GetString());
        Assert.Empty(opened);
        await Task.Delay(450);
        await engine.OpenFromWindows(Command(2,"interrupt",confirmed:true));
        for(int i=0;i<180&&(engine.ActiveCount>0||engine.Delivering||opened.Count!=2);i++)await Task.Delay(90);
        Assert.Empty(failed);
        Assert.Equal(new[]{ids[0],ids[2]}.Order(),opened.Order());
        Assert.Equal("completed",final[ids[0]]);
        Assert.Equal("completed",final[ids[1]]);
        Assert.Equal("interrupted",final[ids[2]]);
        Assert.Empty(El(engine.State()).Values("openingAfter"));
        Assert.Equal(0,engine.ActiveCount);
        foreach(var (id,client) in clients){
            var history=await desktop.Request("thread/turns/list",new{threadId=id,limit=8,itemsView="full"});
            Assert.Single(history.Values("data").SelectMany(x=>x.Values("items")),i=>i.Str("clientId")==client);
            Assert.Empty((await desktop.Request("thread/queue/list",new{threadId=id})).Values("data"));
        }
        log.WriteLine("Reproduced active writer, then resumed the same IDs after completion and confirmed interruption. Cancel left the window untouched.");
    }

    private async Task Composer(Storage storage,Folder f,string phone,string thread)
    {
        File.WriteAllText(Path.Combine(f.Path,"notes.txt"),"fixture-notes-private-body");
        using var engine=new CodexEngine(storage){DesktopMonitoring=()=>false,SteerOnDesktop=(_,_,_,_,_)=>false};
        await engine.Start();
        async Task<JsonElement> Request(object packet,string? device=null){
            JsonElement reply=default;
            await engine.Handle(El(packet),r=>reply=El(r),()=>true,device??phone);
            Assert.NotEqual(JsonValueKind.Undefined,reply.ValueKind);
            return reply;
        }
        object Query(string source,string query)=>new{op="composerHints",rid=Id(),source,project=f.Id,query};
        Assert.Equal("error",(await Request(Query("files","notes"),Id())).Str("kind"));
        var files=await Request(Query("files","notes"));
        Assert.Equal("@notes.txt",Assert.Single(files.Values("items")).Str("token"));
        Assert.DoesNotContain("fixture-notes-private-body",files.GetRawText());
        var skills=await Request(Query("skills","umi-demo"));
        Assert.Equal("composerHints",skills.Str("kind"));
        var skill=Assert.Single(skills.Values("items"));
        Assert.Equal("$umi-demo",skill.Str("token"));Assert.Equal("skill",skill.Str("kind"));
        Assert.DoesNotContain("SKILL.md",skills.GetRawText());
        Assert.DoesNotContain("fixture-skill-private-body",skills.GetRawText());
        Assert.Equal("composerHints",(await Request(Query("apps",""))).Str("kind"));
        var before=El(engine.State()).Get("completions");
        Assert.Empty(before.Values("items"));
        var references=new[]{new{key=skill.Str("key"),kind="skill"}};
        object Send(string text)=>new{op="send",rid=Id(),project=f.Id,thread,desktop=true,background=true,text,references};
        Assert.Equal("error",(await Request(Send("removed mention"))).Str("kind"));
        var submission=Send("Read @notes.txt using $umi-demo");
        Assert.Equal("error",(await Request(submission,Id())).Str("kind"));
        var reply=await Request(Send("Read @notes.txt using $umi-demo"));
        Assert.Equal("accepted",reply.Str("kind"));
        for(int i=0;i<300&&!El(engine.State()).Get("completions").Values("items").Any();i++)await Task.Delay(100);
        var snapshot=El(engine.State()).Get("completions");
        Assert.Equal(before.Str("epoch"),snapshot.Str("epoch"));
        var item=Assert.Single(snapshot.Values("items"));
        Assert.Equal(thread,item.Str("thread"));Assert.Equal(f.Id,item.Str("project"));Assert.NotEmpty(item.Str("turn"));
        Assert.DoesNotContain("notes.txt",snapshot.GetRawText());
        Assert.DoesNotContain("umi-demo",snapshot.GetRawText());
        Assert.Single(El(engine.State()).Get("completions").Values("items"));
        log.WriteLine("Selected project file and native skill, rejected missing access and stale text, observed one private completion.");
    }

    [FixtureFact]
    public async Task TimersRunInOriginalChatsWithoutOpeningThem()
    {
        var home=Path.GetFullPath(DesktopLibrary.Home);
        var root=Directory.GetParent(home)!;
        Assert.Equal(".local",root.Parent!.Name);
        Assert.True(File.Exists(Path.Combine(root.Parent.Parent!.FullName,"tests","schedule-codex.mjs")));
        Assert.StartsWith("umi-timer-test-",root.Name);
        Assert.Equal(Path.Combine(root.FullName,"codex"),home);
        Assert.Null(root.LinkTarget);
        var config=File.ReadAllText(Path.Combine(home,"config.toml"));
        Assert.Contains("model_provider = \"timer_fixture\"",config);
        Assert.Contains("base_url = \"http://127.0.0.1:",config);
        Assert.False(File.Exists(Path.Combine(home,"auth.json")));
        var count=int.Parse(Environment.GetEnvironmentVariable("UMI_TEST_CHAT_COUNT")!);
        Assert.InRange(count,3,MessageSchedule.Limit);
        var scenario=Environment.GetEnvironmentVariable("UMI_TEST_SCENARIO");
        bool mixed=scenario=="mixed";
        var dir=Directory.CreateDirectory(Path.Combine(root.FullName,"work")).FullName;
        var folder=new Folder("timer-test","Test",dir,false);
        var phone=Id();
        using var storage=new Storage(Path.Combine(root.FullName,"link"));
        storage.Change(p=>p with{Folders=[folder],Paired=[new Trust(phone,"Test",Json.Now,DesktopChat:true)],Library=false,
            Internet=false,DesktopQuestions=false,Lan=false,Usb=false});
        var ids=new List<string>();
        using(var seed=new CodexRpc()){
            int done=0;
            seed.Event+=(method,data,_)=>{if(method=="turn/completed"&&data.Get("turn").Str("status")=="completed")Interlocked.Increment(ref done);};
            await seed.Start(dir);
            for(int i=0;i<count;i++){
                var created=await seed.Request("thread/start",new{cwd=dir,sandbox="read-only",approvalPolicy="on-request"});
                var id=created.Get("thread").Str("id");ids.Add(id);
                if(scenario=="question")await seed.Request("thread/name/set",new{threadId=id,name="Fixture "+i});
                await seed.Request("turn/start",new{threadId=id,clientUserMessageId=Id(),input=Attachment.Input(default,"timer-seed")});
            }
            for(int i=0;i<300&&Volatile.Read(ref done)<count;i++)await Task.Delay(100);
            Assert.Equal(count,done);
        }
        if(scenario=="composer"){
            await Composer(storage,folder,phone,ids[0]);return;
        }
        if(scenario=="handoff"){
            await ReturnToDesktop(storage,folder,phone,ids,dir);return;
        }
        if(scenario=="desktop"){
            await DesktopFirst(storage,folder,phone,ids,dir);return;
        }
        if(scenario is "parallel" or "parallel-first"){
            await ParallelInputs(storage,folder,phone,ids[0],dir,scenario=="parallel-first");return;
        }
        if(scenario=="owned"){
            await OwnedQuestion(storage,folder,phone,ids[0],dir);return;
        }
        if(scenario is "manual" or "question" or "burst"){
            await DirectInputs(storage,folder,phone,ids,dir,scenario=="question",scenario=="burst");
            return;
        }
        storage.Change(p=>p with{DesktopFirst=true});
        int scheduledOpens=0;
        using var engine=new CodexEngine(storage){
            SteerOnDesktop=(_,_,_,_,_)=>false,
            OpenDesktopThread=(_,_)=>{Interlocked.Increment(ref scheduledOpens);return Task.FromResult(false);}
        };
        engine.DesktopMonitoring=()=>false;
        var events=new ConcurrentQueue<JsonElement>();
        var submitted=new ConcurrentDictionary<string,long>();
        engine.Broadcast+=o=>{
            var e=El(o);events.Enqueue(e);
            if(e.Str("kind")=="changed")submitted.TryAdd(e.Str("thread"),Json.Now);
        };
        await engine.Start();
        Assert.Equal("ready",El(engine.State()).Str("status"));
        // Two chats stay loaded on another connection. One is busy across
        // the deadline. Equal titles deliberately rule out native UI actions.
        using var other=new CodexRpc();
        int otherDone=0;
        if(mixed){
            other.Event+=(method,data,_)=>{
                if(method=="turn/completed"&&data.Get("turn").Str("status")=="completed")Interlocked.Increment(ref otherDone);
            };
            await other.Start(dir);
            foreach(var id in ids.Take(2))await other.Request("thread/resume",new{threadId=id,excludeTurns=true});
            await other.Request("turn/start",new{threadId=ids[1],clientUserMessageId=Id(),input=Attachment.Input(default,"timer-in-progress")});
        }
        async Task<JsonElement> Request(object body){
            JsonElement reply=default;
            await engine.Handle(El(body),answer=>reply=El(answer),()=>true,phone);
            Assert.Equal("scheduled",reply.Str("kind"));return reply;
        }
        long due=Json.Now+Math.Max(7500,6000+count*180);
        var jobs=new List<(string Thread,string Client)>();
        foreach(var id in scenario=="same"?Enumerable.Repeat(ids[0],count):ids){
            var client=Id();
            var saved=await Request(new{op="schedule",action="save",rid=client,thread=id,project=folder.Id,due,text="timer-fire-"+jobs.Count});
            Assert.Equal(client,saved.Str("saved"));
            jobs.Add((id,client));
        }
        // No phone, chat read, visible window or foreground client after this.
        long first=0;
        while(Json.Now<due+90_000){
            var finished=events.Count(e=>e.Str("kind")=="done"&&e.Str("status")=="completed");
            if(finished>0&&first==0)first=Json.Now;
            if(finished+Volatile.Read(ref otherDone)>=count+(mixed?1:0)&&engine.ActiveCount==0&&!engine.Delivering)break;
            await Task.Delay(120);
        }
        long elapsed=Json.Now-due;
        var snapshot=await Request(new{op="schedule",action="list",rid=Id()});
        for(int i=0;i<60&&snapshot.Values("rows").Any();i++){
            await Task.Delay(250);
            snapshot=await Request(new{op="schedule",action="list",rid=Id()});
        }
        var notices=snapshot.Values("confirmed").ToArray();
        var sent=jobs.Select(j=>submitted[j.Thread]-due).ToArray();
        log.WriteLine("First acknowledged submission per chat ranged from +{0} to +{1} ms.",sent.Min(),sent.Max());
        Assert.All(sent,ms=>Assert.InRange(ms,0,MessageSchedule.Grace));
        log.WriteLine("{0} jobs, first completion +{1} ms, released +{2} ms, receipts {3}, open [{4}]",count,first-due,elapsed,
            notices.Length,string.Join(",",snapshot.Values("rows").Select(j=>j.Str("state"))));
        Assert.Empty(snapshot.Values("rows"));
        Assert.Equal(count,notices.Length);
        Assert.Equal(0,Volatile.Read(ref scheduledOpens));
        Assert.Equal(0,engine.ActiveCount);
        Assert.False(engine.Delivering);
        Assert.Empty(storage.Current.Own);
        if(mixed){Assert.Equal(3,Volatile.Read(ref otherDone));other.Dispose();}
        using var observer=new CodexRpc();
        await observer.Start(dir);
        foreach(var group in jobs.GroupBy(j=>j.Thread)){
            string id=group.Key;
            var list=await observer.Request("thread/queue/list",new{threadId=id});
            Assert.Empty(list.Values("data"));
            var history=await observer.Request("thread/turns/list",new{threadId=id,limit=32,itemsView="full",sortDirection="asc"});
            var turns=history.Values("data").ToArray();
            int prior=mixed&&id==ids[1]?2:1;
            Assert.Equal(prior+group.Count(),turns.Length);
            Assert.All(turns,t=>Assert.Equal("completed",t.Str("status")));
            foreach(var (_,client) in group){
                var notice=Assert.Single(notices,n=>n.Str("id")==client);
                Assert.Equal("accepted",notice.Str("state"));
                Assert.True(notice.Num("changed")>=due);
                var turn=turns[prior++];
                Assert.Equal(turn.Str("id"),CodexEngine.ReceiptTurn(history,client));
                Assert.Single(turns.SelectMany(t=>t.Values("items")),i=>i.Str("type")=="userMessage"&&i.Str("clientId")==client);
                Assert.Contains(turn.Values("items"),i=>i.Str("type")=="agentMessage"&&i.Str("text")=="fixture-response");
            }
            // Another app-server can acquire the original thread again.
            var resumed=await observer.Request("thread/resume",new{threadId=id,excludeTurns=true});
            Assert.Equal(id,resumed.Get("thread").Str("id"));
            Assert.Equal("readOnly",resumed.Get("sandbox").Str("type"));
            Assert.Equal("on-request",resumed.Str("approvalPolicy"));
        }
    }
}
