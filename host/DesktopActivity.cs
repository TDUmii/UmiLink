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
    internal sealed record Completed(string Thread,string Turn,long At);
    private readonly ConcurrentQueue<Completed> completed=new();
    private long since=Json.Now;
    internal bool TryFinished(out Completed? value)=>completed.TryDequeue(out value);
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
    // A missing/inaccessible file, an abort and an empty active list are not
    // success. Look for an explicit terminal marker, also for very fast turns
    // whose start and end were written between two activity polls.
    private static Completed? Completion(ReadOnlySpan<byte> line,string thread,long since)
    {
        var head=line[..Math.Min(Overlap,line.Length)];
        if(head.IndexOf("\"task_complete\""u8)<0)return null;
        var prefix=Encoding.UTF8.GetString(head);
        var marker=Marker().Match(prefix);
        if(!marker.Success||marker.Groups[1].Value!="task_complete")return null;
        const string start="{\"timestamp\":\"";
        int end=prefix.IndexOf('"',start.Length);
        if(end<=start.Length||!DateTimeOffset.TryParse(prefix.AsSpan(start.Length,end-start.Length),System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal,out var stamp))return null;
        long at=stamp.ToUnixTimeMilliseconds();
        if(at<since||at>Json.Now+60000)return null;
        int body=prefix.IndexOf("\"last_agent_message\"",StringComparison.Ordinal);
        var match=Id().Match(body<0?prefix:prefix[..body]);
        return match.Success?new(thread,match.Groups[1].Value,at):null;
    }
    private string Tail(FileStream file,long size,Entry? prior,string thread)
    {
        // Read back from the newest complete line. A partial write is retried
        // on the next file-stamp change; a cached answer only spans append.
        long floor=Math.Max(0,size-64L*1024*1024);
        if(prior!=null)floor=Math.Max(floor,prior.Size-Overlap);
        byte[] buffer=ArrayPool<byte>.Shared.Rent(Block+Overlap);
        string? latest=null;
        List<Completed>? finished=null;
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
                        var line=buffer.AsSpan(start,end-start);
                        var life=Lifecycle(line);
                        if(life!=null){
                            latest??=life;
                            if(life==""&&(prior==null||from+end>=prior.Size)&&Completion(line,thread,since) is {} done)
                                (finished??=[]).Add(done);
                            if(prior==null||from+start<prior.Size||finished?.Count>=24)return latest;
                        }
                    }
                    end=start-1;
                }
                stop=from;
            }
            return latest??prior?.Turn??"";
        }finally{
            ArrayPool<byte>.Shared.Return(buffer,true);
            if(finished!=null)for(int i=finished.Count-1;i>=0;i--)
                if(completed.Count<512)completed.Enqueue(finished[i]);
        }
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
                string turn=Tail(input,size,prior,thread);
                if(known.Count>500)known.Clear();
                known[thread]=new(path,size,modified,turn);return turn;
            }
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){return "";}
    }
    internal void Clear(){since=Json.Now;known.Clear();completed.Clear();}
}

internal sealed partial class CodexEngine
{
    private readonly DesktopActivity activity=new();
    private readonly TurnCompletions completions=new();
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
                    bool changed=false;
                    while(activity.TryFinished(out var row)){
                        if(row==null||before!=Volatile.Read(ref revision)||!scopes.TryGetValue(row.Thread,out var project)||
                            !roots.Contains(project)||!sessionFiles.ContainsKey(row.Thread)||localWriters.ContainsKey(row.Thread))continue;
                        changed|=completions.Finish(project,row.Thread,row.Turn,row.At);
                    }
                    if(changed)Refresh();
                }
            }catch(Exception){}
            try{await Task.Delay(DesktopMonitoring?.Invoke()==true?1200:4400,cancel);}catch(OperationCanceledException){return;}
        }
    }
}
