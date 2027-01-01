using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Threading.Channels;

namespace UmiLink;

internal sealed class Wire(TcpClient socket, SslStream tls, string kid, string name, string via) : IDisposable
{
    public bool SupportsControls {get;init;}
    public bool SupportsMonitor {get;init;}
    public bool SupportsScreenshot {get;init;}
    internal readonly MonitorSession Monitor=new();
    public bool SupportsBoundInternet {get;init;}
    public string SessionId {get;} = Json.Id();
    internal string AccessRevision {get;set;}=Json.Id();
    internal YogaApproval? YogaPending;
    internal long LastYogaRead;
    public string Kid { get; } = kid;
    public string Name { get; } = name;
    public string Via { get; } = via;
    public string Address { get; } = ((IPEndPoint)socket.Client.RemoteEndPoint!).Address.ToString();
    internal IPAddress LocalAddress { get; } = ((IPEndPoint)socket.Client.LocalEndPoint!).Address;
    private const int MaximumJson=1_220_000;
    private readonly record struct Outgoing(byte[] Bytes,Func<bool>? Valid);
    private readonly Channel<Outgoing> queue = Channel.CreateBounded<Outgoing>(new BoundedChannelOptions(768)
        { SingleReader=true, SingleWriter=false, FullMode=BoundedChannelFullMode.Wait });
    private readonly CancellationTokenSource stop = new();
    private readonly object gate = new();
    private readonly Queue<double> recent = new();
    private readonly List<double> samples = new();
    private TaskCompletionSource? pulse;
    private long stamp;
    private bool testing;
    private int closed;
    private object? measured;
    private long buffered;
    public bool Open => Volatile.Read(ref closed)==0;
    public event Action? Stats;
    public object View()
    {
        lock (gate)
        {
            return new {kid=Kid,name=Name,via=Via,boundInternet=SupportsBoundInternet,ip=Via=="wifi"?Address:"", rtt=recent.Count==0?(double?)null:recent.Last(),
                series=recent.ToArray(),testing,count=testing?samples.Count:0,measured};
        }
    }
    internal static async Task<byte[]> Receive(Stream stream,CancellationToken token,int maximum)
    {
        var head=new byte[4];
        await stream.ReadExactlyAsync(head,token);
        var len=BinaryPrimitives.ReadInt32BigEndian(head);
        if (len<2||len>maximum) throw new InvalidDataException("Kích thước bản tin không hợp lệ.");
        var bytes=GC.AllocateUninitializedArray<byte>(len);
        await stream.ReadExactlyAsync(bytes,token);
        return bytes;
    }
    public static async Task<JsonElement> Read(Stream stream,CancellationToken token,int maximum=180000)
        => Parse(await Receive(stream,token,maximum));
    private static JsonElement Parse(byte[] bytes)
    {
        if(bytes.Length>MaximumJson)throw new InvalidDataException();
        using var doc=JsonDocument.Parse(bytes,new JsonDocumentOptions{MaxDepth=15});
        if (doc.RootElement.ValueKind!=JsonValueKind.Object) throw new InvalidDataException();
        return doc.RootElement.Clone();
    }
    public static async Task Write(Stream stream, byte[] data, CancellationToken token)
    {
        var bytes=GC.AllocateUninitializedArray<byte>(data.Length+4);
        BinaryPrimitives.WriteInt32BigEndian(bytes,data.Length);
        data.CopyTo(bytes,4);
        await stream.WriteAsync(bytes,token);
    }
    public void Send(object data) => Enqueue(Json.Bytes(data));
    public void Enqueue(byte[] bytes)=>Enqueue(bytes,null);
    internal void Enqueue(byte[] bytes,Func<bool>? valid)
    {
        if (!Open) return;
        if (Interlocked.Add(ref buffered,bytes.Length)>6*1024*1024 || !queue.Writer.TryWrite(new(bytes,valid))) Dispose();
    }
    public async Task Run(Func<JsonElement,Task> handle)
    {
        var token=stop.Token;
        var writer=Task.Run(async ()=>
        {
            try
            {
                await foreach(var buf in queue.Reader.ReadAllAsync(token))
                {
                    if(buf.Valid?.Invoke()!=false)await Write(tls,buf.Bytes,token);
                    Interlocked.Add(ref buffered,-buf.Bytes.Length);
                }
            }
            catch { Dispose(); }
        });
        var ping=Task.Run(PingLoop);
        int requests=0;
        async Task Dispatch(JsonElement p,bool ordered)
        {
            try{
                // Register a chat submission in wire order before reading
                // the next packet. Other work must not stall the ping reader.
                if(!ordered)await Task.Yield();
                await handle(p);
            }catch(Exception){/* A closed peer cannot receive a response. */}
            finally{Interlocked.Decrement(ref requests);}
        }
        try
        {
            while (!token.IsCancellationRequested)
            {
                var p=await Read(tls,token,MaximumJson);
                var op=p.Str("op",32);
                switch(op)
                {
                    case "pong":
                        lock(gate)
                        {
                            if(p.Num("id")==stamp) pulse?.TrySetResult();
                        }
                        break;
                    // A receipt changes the authorization state used by the next sync.
                    // Keep it in wire order without serializing long Codex operations.
                    case "mediaStart":case "mediaPull":case "mediaStop":
                    case "routeSaved": await handle(p);break;
                    case "benchmark": Benchmark(); break;
                    case "bye": return;
                    default:
                        var ordered=op is "send" or "steer";
                        var priority=ordered||op is "stop" or "decision" or "deliveryStatus";
                        // Leave room for messages and answers when opening
                        // many histories. Reject just the excess operation.
                        if(Interlocked.Increment(ref requests)>(priority?16:12)){
                            Interlocked.Decrement(ref requests);
                            Send(new{kind="error",op,rid=p.Str("rid",80),thread=p.Str("thread",110),
                                message="PC đang xử lý nhiều yêu cầu. Thao tác này chưa được gửi."});
                            break;
                        }
                        _=Dispatch(p,ordered);
                        break;
                }
            }
        }
        finally { Dispose(); await Task.WhenAll(writer,ping); }
    }
    public void Benchmark()
    {
        lock(gate) { if (testing) return; samples.Clear(); testing=true; measured=null; }
        Report();
    }
    private void Report() { Send(new {kind="stats",link=View()}); Stats?.Invoke(); }
    private async Task PingLoop()
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                TaskCompletionSource wait=new(TaskCreationOptions.RunContinuationsAsynchronously);
                long sent=Stopwatch.GetTimestamp();
                lock(gate) { pulse=wait;stamp=sent; }
                Send(new {kind="ping",id=sent});
                await wait.Task.WaitAsync(TimeSpan.FromSeconds(7),stop.Token);
                var ms=Math.Round(Stopwatch.GetElapsedTime(sent).TotalMilliseconds,2);
                bool fast, report;
                lock(gate)
                {
                    recent.Enqueue(ms); while(recent.Count>45) recent.Dequeue();
                    if (testing)
                    {
                        samples.Add(ms);
                        if (samples.Count>=60)
                        {
                            var a=samples.Order().ToArray();
                            measured=new { n=a.Length, p50=a[(a.Length-1)/2],p95=a[(int)Math.Ceiling(a.Length*.95)-1],
                                min=a[0],max=a[^1],avg=Math.Round(a.Average(),2),at=Json.Now,via=Via };
                            testing=false;
                        }
                    }
                    fast=testing;report=!fast || samples.Count%5==0;
                }
                if(report) Report();
                await Task.Delay(fast?35:1800,stop.Token);
            }
        }
        catch { Dispose(); }
    }
    public void Dispose()
    {
        if(Interlocked.Exchange(ref closed,1)!=0) return;
        stop.Cancel(); queue.Writer.TryComplete();
        try { socket.Dispose(); tls.Dispose(); } catch {}
    }
}
