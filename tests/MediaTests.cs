using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Text;
using UmiLink;

namespace UmiLink.Tests;

public sealed class MediaTests:IDisposable
{
    private readonly string temp=Directory.CreateTempSubdirectory("umi-media-").FullName;
    private readonly MediaScope scope;
    private static readonly byte[] Png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
    private static JsonElement El(object input)=>JsonSerializer.SerializeToElement(input,Json.Options);
    public MediaTests(){
        scope=new(Path.Combine(temp,"shared"),Guid.NewGuid().ToString(),Path.Combine(temp,"home"));
        Directory.CreateDirectory(scope.Root);
    }
    private static string Save(string path,byte[] data){
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllBytes(path,data);return path;
    }
    private string Save(string name)=>Save(Path.Combine(scope.Root,name),Png);
    public void Dispose(){Directory.Delete(temp,true);}

    [Fact]
    public void ProductCardsRecognizeLocalLinksAndNeverSerializeBytesOrOpenExternalUrls()
    {
        var path=Save("mẫu ảnh (1).png");
        var escaped=new Uri(path).AbsoluteUri;
        var other=Save("final/v2.png");
        string text=$"![Xem](<{path}>) [Bản sao]({escaped}) [Mẫu](/"+other.Replace('\\','/')+")\n"+
            "![Mạng](https://assets.example.org/private.png)\n[Xem](final/v2.png)";
        var response=El(new{data=new[]{new{items=new[]{new{type="agentMessage",id="msg",text}}}}});
        var row=Assert.Single(CodexEngine.History(response,"prev","",scope).Rows);
        Assert.Equal("prev",row.Source);Assert.Equal(2,row.Media!.Length);
        Assert.Equal("mẫu ảnh (1).png",row.Media[0].Name);
        Assert.Equal("v2.png",row.Media[1].Name);
        Assert.All(row.Media,x=>{Assert.Equal(Png.Length,x.Size);Assert.Equal("",x.Issue);Assert.Equal(32,x.Key.Length);});
        string metadata=Encoding.UTF8.GetString(Json.Bytes(row.Media));
        Assert.DoesNotContain(temp,metadata);Assert.DoesNotContain("http",metadata);
        Assert.DoesNotContain(Convert.ToBase64String(Png),metadata);
        Assert.Single(MediaCatalog.Find(El(new{type="agentMessage",id="answer",text="\u0060final/v2.png\u0060"}),scope));
        Assert.Single(MediaCatalog.Find(El(new{type="agentMessage",id="answer",text=$"[Xem]({escaped})"}),scope));
    }
    [Fact]
    public void PrivateScreenshotIsNeverAdvertisedAlongsideSharedLinks()
    {
        var shot=Save(Path.Combine(temp,"Pictures","Screenshots","Umi Link private.png"),Png);
        var links=new[]{"buttons.png","landscape.png","portrait.png"}.Select(name=>$"[Ảnh](<{Save(name)}>)").ToArray();
        var hidden=$"[Chụp màn hình](<{shot}>)";
        var item=El(new{type="agentMessage",id="report",text=string.Join(" ",Enumerable.Repeat(hidden,35).Concat(links))});
        var files=MediaCatalog.Find(item,scope);
        Assert.Equal(3,files.Length);
        Assert.All(files,x=>Assert.Equal("",x.View.Issue));
        Assert.DoesNotContain("private",Encoding.UTF8.GetString(Json.Bytes(files.Select(x=>x.View))));
        Assert.Empty(MediaCatalog.Find(El(new{type="imageView",id="view",path=shot}),scope));
        Assert.Empty(MediaCatalog.Find(El(new{type="userMessage",id="u",content=new[]{new{type="localImage",path=shot}}}),scope));
        Assert.Equal("scope",MediaCatalog.Local(scope,shot)!.View.Issue);
    }
    [Fact]
    public void GenerationAndVisualizationAreConfinedToTheSelectedThread()
    {
        string gen=Save(Path.Combine(scope.Home,"generated_images",scope.Thread,"gen.png"),Png);
        string visual=Save(Path.Combine(scope.Home,"visualizations","2026","12","29",scope.Thread,"result.png"),Png);
        string attachment=Save(Path.Combine(scope.Home,"attachments",scope.Thread,"copy.png"),Png);
        var generated=El(new{type="imageGeneration",id="gen",savedPath=gen,result="not-needed",status="completed"});
        var file=Assert.Single(MediaCatalog.Find(generated,scope));
        using(var stream=MediaCatalog.Open(file)){
            using var result=new MemoryStream();stream.CopyTo(result);Assert.Equal(Png,result.ToArray());
        }
        Assert.Equal(file.View.Key,Assert.Single(MediaCatalog.Find(El(new{type="imageGeneration",id="gen"}),scope)).View.Key);
        foreach(var path in new[]{gen,visual,attachment}){
            Assert.Equal("",MediaCatalog.Local(scope,path)!.View.Issue);
            Assert.Equal("scope",MediaCatalog.Local(scope with{Thread="different"},path)!.View.Issue);
        }
        Assert.Empty(MediaCatalog.Find(El(new{type="agentMessage",id="hidden",moderation=new{display=new{mode="hide"}},text=$"[X]({gen})"}),scope));
        Assert.Empty(MediaCatalog.Find(El(new{type="imageGeneration",id="gen",status="failed",savedPath=gen}),scope));
        var user=El(new{type="userMessage",id="u",content=new object[]{new{type="localImage",path=attachment}}});
        var row=Assert.Single(CodexEngine.History(El(new{data=new[]{new{items=new[]{user}}}}),"","",scope).Rows);
        Assert.Empty(row.Text);Assert.Equal("copy.png",Assert.Single(row.Media!).Name);
    }
    [Fact]
    public void ToolOutputsAndInlineImagesStayOffTheHistoryWire()
    {
        string code=Convert.ToBase64String(Png),url="data:image/png;base64,"+code;
        var items=new object[]{
            new{type="dynamicToolCall",id="d",tool="test",contentItems=new[]{new{type="inputImage",imageUrl=url}}},
            new{type="mcpToolCall",id="m",tool="test",result=new{content=new[]{new{type="image",data=code,mimeType="image/png"}}}},
            new{type="functionCallOutput",id="f",output=new[]{new{type="input_image",image_url=url}}},
            new{type="imageGeneration",id="g",result=code},
            new{type="userMessage",id="u",content=new[]{new{type="image",url}}},
            new{type="agentMessage",id="a",text="![Test]("+url+")"}
        };
        var rows=CodexEngine.History(El(new{data=new[]{new{items}}}),"older","",scope).Rows;
        Assert.Equal(items.Length,rows.Length);
        var onWire=Encoding.UTF8.GetString(Json.Bytes(rows));
        Assert.DoesNotContain(code,onWire);Assert.DoesNotContain("base64",onWire);
        foreach(var row in rows){
            var entry=Assert.Single(MediaCatalog.Find(El(items.Single(it=>El(it).Str("id")==row.Id)),scope));
            Assert.Equal(entry.View,Assert.Single(row.Media!));Assert.Equal("older",row.Source);
            using var stream=MediaCatalog.Open(entry);
            Assert.Equal(Png.Length,stream.Length);
        }
    }
    [Theory]
    [InlineData(@"\\server\share\image.jpg")]
    [InlineData(@"\\?\D:\sample.png")]
    [InlineData(@"..\sensitive.png")]
    [InlineData(@"..%2fhidden.png")]
    [InlineData(@"test:private.jpg")]
    [InlineData("file://server/share/movie.mp4")]
    [InlineData("https://example.org/pic.jpg")]
    [InlineData("javascript:alert(1)")]
    [InlineData(".git/hidden.png")]
    [InlineData("app.svg")]
    [InlineData("picture.png.exe")]
    [InlineData("name.png:other.png")]
    [InlineData("img%00.png")]
    public void InvalidMediaNeverOpens(string path)
    {
        var entry=MediaCatalog.Local(scope,path);
        Assert.True(entry==null||entry.View.Issue!="");
    }
    [Fact]
    public void PathBoundariesAndContentAreValidatedAgainAtOpen()
    {
        var outside=Save(Path.Combine(scope.Root+"-other","project.png"),Png);
        Assert.Equal("scope",MediaCatalog.Local(scope,outside)!.View.Issue);
        Assert.Equal("missing",MediaCatalog.Local(scope,"gone.jpg")!.View.Issue);
        var changed=Save("changed.png");
        var old=MediaCatalog.Local(scope,changed)!;
        File.AppendAllText(changed,"edited");
        Assert.NotEqual(old.View.Key,MediaCatalog.Local(scope,changed)!.View.Key);
        Assert.Throws<InvalidDataException>(()=>MediaCatalog.Open(old));
        var bad=Save(Path.Combine(scope.Root,"spoof.mp4"),Png);
        Assert.Throws<InvalidDataException>(()=>MediaCatalog.Open(MediaCatalog.Local(scope,bad)!));
        File.WriteAllText(changed,"<svg onload='alert(1)'/>");
        Assert.Throws<InvalidDataException>(()=>MediaCatalog.Open(MediaCatalog.Local(scope,changed)!));
    }
    [Theory]
    [InlineData(199999999L,true)]
    [InlineData(200000000L,false)]
    [InlineData(209715200L,false)]
    [InlineData(0L,false)]
    public void VideoLimitIsStrictAndDecimal(long length,bool permitted)
    {
        var path=Path.Combine(scope.Root,"clip.mp4");
        using(var s=File.Create(path)){s.Write(new byte[]{0,0,0,24});s.Write("ftypisom"u8);s.SetLength(length);}
        var entry=MediaCatalog.Local(scope,path)!;
        Assert.Equal(permitted,entry.View.Issue=="");Assert.Equal(length,entry.View.Size);
        if(permitted){using var s=MediaCatalog.Open(entry);Assert.Equal(length,s.Length);}
        else Assert.Throws<InvalidDataException>(()=>MediaCatalog.Open(entry));
    }
    private static MediaSource Buffer(byte[] data,Func<bool>? allowed=null)=>new(new MediaRef("key","clip.mp4","video","video/mp4",data.Length),
        new MemoryStream(data,false),allowed??(()=>true));
    [Fact]
    public async Task OnlyGrantedWindowsAreSentAndOffsetsRoundTrip()
    {
        var data=new byte[MediaTransfer.Chunk*9+781];new Random(21).NextBytes(data);
        var messages=new ConcurrentQueue<JsonElement>();var frames=new List<byte[]>();
        var info=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var media=new MediaTransfer((_,alive)=>Task.FromResult(Buffer(data,alive)),()=>true,msg=>{messages.Enqueue(El(msg));info.TrySetResult();},frames.Add);
        var rid=Guid.NewGuid().ToString();
        media.Handle(El(new{op="mediaStart",rid}));
        await info.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal("mediaInfo",Assert.Single(messages).Str("kind"));Assert.Empty(frames);
        media.Handle(El(new{op="mediaPull",rid=Guid.NewGuid().ToString(),offset=0,chunks=4}));
        Assert.Empty(frames);
        using var output=new MemoryStream();
        while(output.Length<data.Length){
            frames.Clear();
            media.Handle(El(new{op="mediaPull",rid,offset=output.Length,chunks=4}));
            Assert.InRange(frames.Count,1,4);
            foreach(var frame in frames){
                Assert.Equal(new byte[]{0x55,0x4d,1},frame[..3]);Assert.Equal(rid,Encoding.ASCII.GetString(frame,3,36));
                Assert.Equal(output.Length,BinaryPrimitives.ReadInt32BigEndian(frame.AsSpan(39,4)));
                output.Write(frame.AsSpan(43));
            }
        }
        Assert.Equal(data,output.ToArray());
        frames.Clear();media.Handle(El(new{op="mediaPull",rid,offset=0,chunks=1}));Assert.Empty(frames);
    }
    [Theory]
    [InlineData("revoked")]
    [InlineData("stopped")]
    [InlineData("wrongOffset")]
    [InlineData("excessCredit")]
    public async Task AccessChangeOrBadRequestCannotContinue(string mode)
    {
        bool allowed=true;
        var info=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int transferred=0;
        using var media=new MediaTransfer((_,_)=>Task.FromResult(Buffer(Png,()=>allowed)),()=>true,_=>info.TrySetResult(),frame=>transferred+=frame.Length);
        var rid=Guid.NewGuid().ToString();
        media.Handle(El(new{op="mediaStart",rid}));
        await info.Task.WaitAsync(TimeSpan.FromSeconds(3));
        if(mode=="revoked")allowed=false;
        if(mode=="stopped")media.Handle(El(new{op="mediaStop",rid}));
        media.Handle(El(new{op="mediaPull",rid,offset=mode=="wrongOffset"?1:0,chunks=mode=="excessCredit"?5:1}));
        Assert.Equal(0,transferred);
    }
    [Theory]
    [InlineData("bytes=0-1",206,0,2)]
    [InlineData("bytes=-3",206,7,3)]
    [InlineData("bytes=5-",206,5,5)]
    [InlineData("bytes=5-999",206,5,5)]
    [InlineData("",200,0,10)]
    [InlineData("bytes=10-",416,0,0)]
    [InlineData("bytes=4-3",416,0,0)]
    [InlineData("bytes=1-2,3-6",416,0,0)]
    public void LocalSeekingIsBoundedAndUncached(string range,int status,int first,int length)
    {
        var data=Enumerable.Range(0,10).Select(i=>(byte)i).ToArray();
        using var source=Buffer(data);
        var reply=DesktopMedia.Serve(source,range);
        Assert.Equal(status,reply.Status);Assert.Contains("no-store",reply.Headers);
        Assert.Contains("Content-Length: "+length,reply.Headers);
        if(status==416){Assert.Null(reply.Body);return;}
        using var result=new MemoryStream();reply.Body!.CopyTo(result);Assert.Equal(data[first..(first+length)],result.ToArray());
    }
}
