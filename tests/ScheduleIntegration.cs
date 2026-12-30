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
                await seed.Request("turn/start",new{threadId=id,clientUserMessageId=Id(),input=Attachment.Input(default,"timer-seed")});
            }
            for(int i=0;i<300&&Volatile.Read(ref done)<count;i++)await Task.Delay(100);
            Assert.Equal(count,done);
        }
        using var engine=new CodexEngine(storage);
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
