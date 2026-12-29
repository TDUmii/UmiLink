using System.Buffers.Binary;
using System.Drawing;
using System.Net;
using System.Text;
using Microsoft.Data.Sqlite;
using UmiLink;

namespace UmiLink.Tests;

public sealed class CoreTests
{
    private static JsonElement El(object o)=>JsonSerializer.SerializeToElement(o,Json.Options);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    [InlineData(2049)]
    [InlineData(int.MaxValue)]
    public async Task InvalidLengthRejectedBeforeAllocation(int length)
    {
        var head=new byte[4];BinaryPrimitives.WriteInt32BigEndian(head,length);
        await Assert.ThrowsAsync<InvalidDataException>(()=>Wire.Receive(new MemoryStream(head),default,2048));
    }
    [Fact]
    public async Task FrameBoundariesRoundTripInOrder()
    {
        using var stream=new MemoryStream();
        foreach(var id in new[]{"Đồng bộ","Cảm ơn","🌸"})await Wire.Write(stream,Json.Bytes(new {id}),default);
        stream.Position=0;
        foreach(var id in new[]{"Đồng bộ","Cảm ơn","🌸"})Assert.Equal(id,(await Wire.Read(stream,default)).Str("id"));
        Assert.Equal(stream.Length,stream.Position);
        await Assert.ThrowsAsync<EndOfStreamException>(()=>Wire.Read(stream,default));
    }
    [Fact]
    public async Task OnlyObjectsPassTheHandshake()
    {
        using var stream=new MemoryStream();await Wire.Write(stream,Encoding.UTF8.GetBytes("[]"),default);
        stream.Position=0;
        await Assert.ThrowsAsync<InvalidDataException>(()=>Wire.Read(stream,default));
    }
    [Fact]
    public void NetworkScope()
    {
        var a=new LinkServer.Adapter(IPAddress.Parse("192.168.18.2"),IPAddress.Parse("255.255.255.0"),IPAddress.Parse("192.168.18.255"),"Test");
        Assert.True(a.Includes(IPAddress.Parse("192.168.18.47")));
        Assert.False(a.Includes(a.Ip));Assert.False(a.Includes(IPAddress.Loopback));
        Assert.False(a.Includes(IPAddress.Parse("192.168.19.47")));Assert.False(a.Includes(IPAddress.IPv6Loopback));
    }
    [Fact]
    public void SettingsArePrivateAndReloaded()
    {
        using var root=new Scratch();string key;
        using(var s=new Storage(root.Path))
        {
            Assert.False(s.Current.Library);Assert.True(s.Current.DesktopQuestions);
            Assert.False(s.Current.Folders[0].Write);Assert.Empty(s.Current.Paired);
            s.Change(x=>x with {Name="PRIVATE_FIXTURE_NAME",Library=true});
            key=s.Key;Assert.Equal(64,key.Length);
            Assert.DoesNotContain("PRIVATE_FIXTURE_NAME",Encoding.UTF8.GetString(File.ReadAllBytes(System.IO.Path.Combine(root.Path,"prefs.dat"))));
        }
        using var second=new Storage(root.Path);
        Assert.Equal(key,second.Key);Assert.Equal("PRIVATE_FIXTURE_NAME",second.Current.Name);Assert.True(second.Current.Library);
        Assert.NotEqual(Json.CheckCode(key,"phone1"),Json.CheckCode(key,"phone2"));
    }
    [Fact]
    public void RejectsNonCodexTargets()
    {
        string official=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps",
            "OpenAI.Codex_1.0.0.0_x64__2p2nqsd0c76g0","app","ChatGPT.exe");
        Assert.True(CodexWindow.IsCodexDesktopPath(official));
        Assert.False(CodexWindow.IsCodexDesktopPath(official.Replace("OpenAI.Codex","Other.Codex")));
        Assert.False(CodexWindow.IsCodexDesktopPath(@"C:\Downloads\ChatGPT.exe"));
        Assert.False(CodexWindow.IsCodexDesktopPath(official+".old"));
    }
    [Fact]
    public void ImagesMustBeSmallInlineJpegFiles()
    {
        using var bitmap=new Bitmap(32,24);
        using var stream=new MemoryStream();
        bitmap.Save(stream,System.Drawing.Imaging.ImageFormat.Jpeg);
        var jpeg=stream.ToArray();
        string data="data:image/jpeg;base64,"+Convert.ToBase64String(jpeg);
        var input=El(Attachment.Input(El(new {image=data}),"Check"));
        Assert.Equal(data,input[1].Str("url"));Assert.Equal("image",input[1].Str("type"));
        Assert.Single(Attachment.Input(El(new {}),"Check"));
        foreach(var bad in new[]{"file:///test.jpg","https://example.invalid/test.jpg","data:image/svg+xml,<svg/>",data[..35],data+new string('x',1000030)})
            Assert.Throws<InvalidDataException>(()=>Attachment.Input(El(new {image=bad}),"Check"));
    }
    [Fact]
    public void QuotaUsesOnlyLatestSamplesForTheSelectedPool()
    {
        using var root=new Scratch();
        root.Db("codex_accounts.sqlite","CREATE TABLE summaries(account_id TEXT,position INTEGER,source INTEGER);INSERT INTO summaries VALUES('fixture-A',1,0),('fixture-B',2,0),('other',3,0),('ignored',4,2);");
        root.Db("codex-quota-history-v1.sqlite","CREATE TABLE quota_samples(account_id TEXT,short_remaining INTEGER,weekly_remaining INTEGER,observed_at INTEGER);INSERT INTO quota_samples VALUES('fixture-A',10,30,1),('fixture-A',90,70,3),('fixture-B',85,35,4),('other',14,19,5);");
        root.Db("codex_local_access_logs.sqlite","CREATE TABLE request_logs(id INTEGER,output_tokens INTEGER,output_generation_ms INTEGER,timestamp INTEGER,success INTEGER);INSERT INTO request_logs VALUES(1,368,10000,99,1),(2,800,1000,100,0);");
        using var stats=new CockpitStats(root.Path);
        var s=stats.Read(["fixture-A","fixture-B","fixture-A"]);
        Assert.True(s.Available);Assert.Equal(2,s.Members);Assert.Equal(175,s.Five);Assert.Equal(105,s.Week);
        Assert.Equal(36.8,s.Speed);Assert.Equal("pool",s.Source);
        Assert.DoesNotContain("fixture",JsonSerializer.Serialize(s));
        var all=stats.Read([]);Assert.Equal(3,all.Members);Assert.Equal(189,all.Five);
    }
    [Fact]
    public void ReadOnlyDisplayOfMetadataAndThreadOwnership()
    {
        using var root=new Scratch();
        string chat=Guid.NewGuid().ToString(),free=Guid.NewGuid().ToString(),nested=Guid.NewGuid().ToString();
        var prefs=new Dictionary<string,object>{
            ["local-projects"]=new Dictionary<string,object>{
                ["one"]=new {name="Parent",rootPaths=new[]{@"D:\Demo"}},
                ["two"]=new {name="Custom",rootPaths=new[]{@"D:\Demo\Work"}}},
            ["pinned-project-ids"]=new[]{"two"},["project-order"]=new[]{"one","two"},
            ["thread-project-assignments"]=new Dictionary<string,object>{[chat]=new {projectId="one",projectKind="local"}},
            ["projectless-thread-ids"]=new[]{free},["private"]="DO_NOT_FORWARD"};
        File.WriteAllBytes(Path.Combine(root.Path,".codex-global-state.json"),Json.Bytes(prefs));
        root.Db("state_5.sqlite","CREATE TABLE projects(id TEXT,name TEXT,position INT);CREATE TABLE project_roots(project_id TEXT,path TEXT,position INT);INSERT INTO projects VALUES('server','Custom',0);INSERT INTO project_roots VALUES('server','D:\\Demo\\Work',0);");
        var layout=DesktopLibrary.Read(root.Path);
        Assert.Equal("Custom",layout.Groups[0].Name);Assert.Equal(2,layout.Groups.Length);
        var page=El(new {data=new[]{chat,free,nested}.Select(id=>new {id,name="Title",cwd=@"D:\Demo\Work\Sub",updatedAt=12}).ToArray()});
        var view=DesktopLibrary.Build(layout,[new Folder("write","Parent",@"D:\Demo",true)],page,false,_=>false);
        Assert.Equal("one",view.Rows[0].Group);Assert.Equal("other",view.Rows[1].Group);Assert.Equal("two",view.Rows[2].Group);
        Assert.All(view.Rows,x=>Assert.False(view.Folders.Single(f=>f.Id==x.Project).Write));
        Assert.DoesNotContain("DO_NOT_FORWARD",JsonSerializer.Serialize(view));
        Assert.True(view.Groups[0].Pinned);
    }
    [Fact]
    public void HistoryPaginationKeepsUserMessagesAndNeverEmitsReasoning()
    {
        var items=Enumerable.Range(0,175).Select(i=>new {id="i"+i,type="agentMessage",text=new string('a',1600),startedAtMs=1000+i}).Cast<object>().ToList();
        items.Add(new {id="secret",type="reasoning",text="INTERNAL"});items.Add(new {id="u",type="userMessage",startedAtMs=9000,content=new[]{new {type="text",text="# Files mentioned by the user:\nfile\n# My request:\nHello"}}});
        var response=El(new {data=new[]{new {items,startedAt=1}},nextCursor="server-next"});
        var page=CodexEngine.History(response,"","");
        Assert.Equal("Hello",page.Rows[^1].Text);Assert.Equal(9000,page.Rows[^1].Time);
        var merged=page.Rows.ToList();
        while(page.Cursor.StartsWith("umi.",StringComparison.Ordinal))
        {
            var (source,anchor)=CodexEngine.HistoryCursor(page.Cursor);
            page=CodexEngine.History(response,source,anchor);merged.InsertRange(0,page.Rows);
        }
        Assert.Equal("server-next",page.Cursor);Assert.Equal(176,merged.Count);
        Assert.Equal(176,merged.Select(m=>m.Id).Distinct().Count());
        Assert.Equal("i0",merged[0].Id);Assert.DoesNotContain(merged,m=>m.Text=="INTERNAL");
        Assert.Throws<InvalidOperationException>(()=>CodexEngine.HistoryCursor("umi.wrong"));
    }
}
internal sealed class Scratch: IDisposable
{
    public string Path{get;}=Directory.CreateTempSubdirectory("umi-unit-").FullName;
    public void Db(string name,string sql)
    {
        using var connection=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=System.IO.Path.Combine(Path,name),Pooling=false}.ToString());
        connection.Open();using var cmd=connection.CreateCommand();cmd.CommandText=sql;cmd.ExecuteNonQuery();
    }
    public void Dispose()=>Directory.Delete(Path,true);
}
