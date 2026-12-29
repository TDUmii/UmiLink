using System.Buffers.Binary;
using System.Text;

namespace UmiLink;

internal sealed partial class CodexEngine
{
    internal async Task<MediaSource> OpenMedia(JsonElement request,Func<bool> connected)
    {
        var generation=Volatile.Read(ref revision);
        var project=request.Str("project",40);
        var thread=request.Str("thread",110);
        var parent=request.Str("item",200);
        var key=request.Str("key",64);
        var cursor=request.Str("cursor",3000);
        var folder=Project(project);
        bool Allowed()=>connected()&&generation==Volatile.Read(ref revision)&&status=="ready"&&
            Projects().Contains(folder)&&scopes.GetValueOrDefault(thread)==project;
        if(parent==""||key.Length!=32||!connected()||status!="ready")throw new InvalidDataException();
        await CheckScope(thread,folder);
        if(!Allowed())throw new InvalidDataException();
        var page=await rpc.Request("thread/turns/list",new {threadId=thread,limit=8,sortDirection="desc",itemsView="full",
            cursor=cursor==""?null:cursor},25);
        var item=page.Values("data").SelectMany(turn=>turn.Values("items")).FirstOrDefault(x=>x.Str("id",200)==parent);
        if(item.ValueKind!=JsonValueKind.Object||!Allowed())throw new InvalidDataException();
        var entry=MediaCatalog.Find(item,new(folder.Path,thread,DesktopLibrary.Home)).SingleOrDefault(x=>x.View.Key==key);
        if(entry==null||entry.View.Issue!=""||entry.View.Kind!=request.Str("mediaKind",12)||
            entry.View.Size!=request.Num("size")||!Allowed())throw new InvalidDataException();
        return new(entry.View,MediaCatalog.Open(entry),Allowed);
    }
}

internal sealed class MediaSource(MediaRef view,Stream input,Func<bool> allowed):IDisposable
{
    internal MediaRef View {get;}=view;
    internal void Read(long offset,Span<byte> target)
    {
        lock(input){
            if(!allowed()||offset<0||offset>View.Size-target.Length||input.Length!=View.Size)throw new InvalidDataException();
            input.Position=offset;
            input.ReadExactly(target);
            if(!allowed())throw new InvalidDataException();
        }
    }
    public void Dispose(){lock(input)input.Dispose();}
}

// A single, credit-limited foreground transfer belongs to one authenticated Wire.
// No new listener or URL is exposed on the PC. No credit means no payload bytes.
internal sealed class MediaTransfer(Func<JsonElement,Func<bool>,Task<MediaSource>> open,Func<bool> allowed,
    Action<object> send,Action<byte[]> enqueue):IDisposable
{
    internal const int Header=43,Chunk=131072,MaxChunks=4;
    internal const string CannotOpen="Không mở được tệp. Hãy tải lại hội thoại và kiểm tra tệp trên PC.";
    private readonly object gate=new();
    private MediaSource? source;
    private string current="";
    private int offset,loading;
    private long generation,deadline;
    private bool disposed;
    private System.Threading.Timer? timer;

    internal void Handle(JsonElement p)
    {
        string id=p.Str("rid",80);
        if(!Guid.TryParseExact(id,"D",out _))return;
        lock(gate){
            if(disposed||!allowed())return;
            switch(p.Str("op")){
                case "mediaStart":
                    Reset();
                    if(loading>=2){Fail(id,"PC đang mở tệp. Hãy chờ một chút rồi thử lại.");break;}
                    current=id;
                    loading++;
                    var tag=generation;
                    ResetDeadline();
                    _=Task.Run(()=>Prepare(p,id,tag));
                    break;
                case "mediaStop" when id==current:Reset();break;
                case "mediaPull" when id==current:
                    try{
                        long count=p.Num("chunks");
                        if(source==null||p.Get("offset").ValueKind!=JsonValueKind.Number||!p.Get("offset").TryGetInt64(out long where)
                            ||offset!=where||count is <1 or >MaxChunks)throw new InvalidDataException();
                        for(int n=0;n<count;n++){
                            int length=(int)Math.Min(Chunk,source.View.Size-offset);
                            var frame=GC.AllocateUninitializedArray<byte>(Header+length);
                            frame[0]=0x55;frame[1]=0x4d;frame[2]=1;
                            Encoding.ASCII.GetBytes(id,frame.AsSpan(3,36));
                            BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(39,4),offset);
                            source.Read(offset,frame.AsSpan(Header));
                            if(!allowed())throw new InvalidDataException();
                            enqueue(frame);offset+=length;
                            if(offset==source.View.Size){Reset();break;}
                        }
                        if(current!="")ResetDeadline();
                    }catch{Fail(id,CannotOpen);}
                    break;
            }
        }
    }
    private async Task Prepare(JsonElement p,string id,long tag)
    {
        bool Current()=>Volatile.Read(ref generation)==tag&&allowed();
        MediaSource? ready=null;
        try{if(Current())ready=await open(p,Current);}catch{}
        lock(gate){
            loading--;
            if(!Current()){ready?.Dispose();return;}
            if(ready==null){Fail(id,CannotOpen);return;}
            source=ready;ResetDeadline();
            send(new{kind="mediaInfo",rid=id,ready.View.Size,ready.View.Mime,mediaKind=ready.View.Kind});
        }
    }
    private void ResetDeadline()
    {
        deadline=Environment.TickCount64+35000;
        timer??=new(_=>{
            lock(gate)if(current!=""){
                long remaining=deadline-Environment.TickCount64;
                if(remaining<=0)Fail(current,"Đã ngừng tải vì quá thời gian chờ.");
                else timer?.Change((int)remaining,Timeout.Infinite);
            }
        },null,Timeout.Infinite,Timeout.Infinite);
        timer.Change(35000,Timeout.Infinite);
    }
    private void Fail(string id,string message)
    {
        Reset();
        if(!disposed&&allowed())send(new{kind="mediaError",rid=id,message});
    }
    private void Reset()
    {
        Interlocked.Increment(ref generation);
        timer?.Change(Timeout.Infinite,Timeout.Infinite);
        current="";offset=0;source?.Dispose();source=null;
    }
    public void Dispose(){lock(gate){if(disposed)return;disposed=true;Reset();timer?.Dispose();timer=null;}}
}
