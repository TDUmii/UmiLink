using System.Buffers;
using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;

namespace UmiLink;

// A separate stdio reader sees Desktop-owned live turns as "interrupted".
// Recognize only lifecycle rows in paths supplied by Codex. Never return raw
// events, arguments, reasoning, messages or other session contents to clients.
internal sealed partial class DesktopActivity
{
    private sealed record Entry(string Path,long Size,long Modified,string Turn);
    private readonly ConcurrentDictionary<string,Entry> known=new();
    private readonly object[] gates=Enumerable.Range(0,32).Select(_=>new object()).ToArray();
    private const int Block=65536,Overlap=2048;
    [GeneratedRegex(@"\A\{""timestamp"":""[^""]{10,45}"",(?:""ordinal"":\d+,)?""type"":""event_msg"",""payload"":\{""type"":""(task_started|task_complete|turn_aborted)""",RegexOptions.CultureInvariant)]
    private static partial Regex Marker();
    [GeneratedRegex(@"""turn_id"":""([A-Za-z0-9_-]{8,110})""",RegexOptions.CultureInvariant)]
    private static partial Regex Id();

    internal static string? Lifecycle(ReadOnlySpan<byte> line)
    {
        if(line.Length<50||!line.StartsWith("{\"timestamp\":"u8)||line[..Math.Min(180,line.Length)].IndexOf("\"event_msg\""u8)<0)return null;
        var head=line[..Math.Min(Overlap,line.Length)];
        if(head.IndexOf("\"task_started\""u8)<0&&head.IndexOf("\"task_complete\""u8)<0&&head.IndexOf("\"turn_aborted\""u8)<0)return null;
        string prefix=Encoding.UTF8.GetString(head);
        var kind=Marker().Match(prefix);
        if(!kind.Success)return null;
        if(kind.Groups[1].Value!="task_started")return "";
        var turn=Id().Match(prefix);
        return turn.Success?turn.Groups[1].Value:null;
    }
    private static string Tail(FileStream file,long size,Entry? prior)
    {
        // Read back from the newest complete line. A partial write is retried
        // on the next file-stamp change; a cached answer only spans append.
        long floor=Math.Max(0,size-64L*1024*1024);
        if(prior!=null)floor=Math.Max(floor,prior.Size-Overlap);
        byte[] buffer=ArrayPool<byte>.Shared.Rent(Block+Overlap);
        try{
            long stop=size;
            while(stop>floor){
                var from=Math.Max(floor,stop-Block);
                file.Position=from;
                int length=(int)Math.Min(size-from,Block+Overlap);
                file.ReadExactly(buffer.AsSpan(0,length));
                int end=length;
                while(end>0){
                    int start=buffer.AsSpan(0,end).LastIndexOf((byte)'\n')+1;
                    if((from==0||start!=0)&&start<stop-from&&
                        (end<length||from+length!=size||end-start>=Overlap)){
                        var life=Lifecycle(buffer.AsSpan(start,end-start));
                        if(life!=null)return life;
                    }
                    end=start-1;
                }
                stop=from;
            }
            return prior?.Turn??"";
        }finally{ArrayPool<byte>.Shared.Return(buffer,true);}
    }
    internal string Inspect(string thread,string? path)
    {
        if(path==null)return "";
        try{
            var file=new FileInfo(path);
            if(!file.Exists||file.LinkTarget!=null||file.LastWriteTimeUtc<DateTime.UtcNow.AddHours(-36))return "";
            long modified=file.LastWriteTimeUtc.Ticks,size=file.Length;
            lock(gates[thread.GetHashCode()&(gates.Length-1)]){
                known.TryGetValue(thread,out var prior);
                if(prior!=null&&prior.Path==path&&prior.Modified==modified&&prior.Size==size)return prior.Turn;
                if(prior!=null&&(prior.Path!=path||size<=prior.Size||modified<prior.Modified))prior=null;
                using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                string turn=Tail(input,size,prior);
                if(known.Count>500)known.Clear();
                known[thread]=new(path,size,modified,turn);return turn;
            }
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){return "";}
    }
    internal void Clear()=>known.Clear();
}

internal sealed partial class CodexEngine
{
    private readonly DesktopActivity activity=new();
    private volatile string[] desktopActive=[];
    private string DesktopTurn(string thread)=>activity.Inspect(thread,sessionFiles.GetValueOrDefault(thread));
    private async Task WatchDesktopActivity()
    {
        var cancel=stopQuestions.Token;
        while(!cancel.IsCancellationRequested){
            try{
                if(status=="ready"){
                    var roots=Projects().Select(f=>f.Id).ToHashSet();
                    var before=Volatile.Read(ref revision);
                    var live=new List<string>();
                    foreach(var (id,path) in sessionFiles){
                        if(cancel.IsCancellationRequested)return;
                        if(!scopes.TryGetValue(id,out var project)||!roots.Contains(project)||localWriters.ContainsKey(id)||
                            path.Contains(@"\archived_sessions\",StringComparison.OrdinalIgnoreCase))continue;
                        if(activity.Inspect(id,path)!="")live.Add(id);
                    }
                    live.Sort(StringComparer.Ordinal);
                    if(before==Volatile.Read(ref revision)&&!desktopActive.SequenceEqual(live)){
                        desktopActive=live.ToArray();Broadcast?.Invoke(new{kind="desktopActivity",threads=desktopActive});
                    }
                }
            }catch(Exception){}
            try{await Task.Delay(DesktopMonitoring?.Invoke()==true?1200:4400,cancel);}catch(OperationCanceledException){return;}
        }
    }
}
