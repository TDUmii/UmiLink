using System.Diagnostics;
using System.Text;

namespace UmiLink;

internal sealed partial class CockpitStats
{
    // History has percentages only. The official CLI can read each cached
    // quota without refreshing the account. Keys never leave this process
    // except as one literal argument to that local executable.
    internal sealed record ResetInfo(long Five,long Week,int? FiveRemaining,int? WeekRemaining);
    private sealed record CachedWindow(ResetInfo? Info,long Checked,long Recheck,long Sample);
    private readonly Dictionary<string,CachedWindow> resets=new(StringComparer.Ordinal);
    internal Func<string,CancellationToken,Task<ResetInfo?>>? CachedReset {get;set;}
    internal static ResetInfo? ParseReset(JsonElement response,string key,long now)
    {
        if(key.Length is 0 or >170||response.Str("platform")!="codex"||response.Str("accountId")!=key)return null;
        var data=response.Get("quota").Get("data");
        (long At,int? Remaining) Window(string name,int minutes){
            var w=data.Get(name);
            if(w.Num("windowMinutes")!=minutes)return (0,null);
            var seconds=w.Num("resetAt");
            if(seconds is <946684800 or >32_503_680_000L)return (0,null);
            var at=seconds*1000;
            // Allow a little clock skew. Never extrapolate from the sample.
            if(at>now+minutes*60_000L+300_000L)return (0,null);
            var pct=w.Get("remainingPercent");
            int? left=pct.ValueKind==JsonValueKind.Number&&pct.TryGetInt32(out var n)&&n is >=0 and <=100?n:null;
            return (at,left);
        }
        var five=Window("hourly",300);
        var week=Window("weekly",10080);
        return five.At==0&&week.At==0?null:new(five.At,week.At,five.Remaining,week.Remaining);
    }
    private static async Task<ResetInfo?> ReadCachedReset(string key,CancellationToken token)
    {
        if(key.Length is 0 or >170||key[0]=='-'||key.Any(char.IsControl))return null;
        var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Cockpit Tools","cockpit-cli-bundled.exe");
        if(!File.Exists(exe))return null;
        var psi=new ProcessStartInfo(exe){CreateNoWindow=true,UseShellExecute=false,
            RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
        foreach(var arg in new[]{"--json","account","quota","codex",key})psi.ArgumentList.Add(arg);
        using var child=Process.Start(psi);
        if(child==null)return null;
        using var cutoff=CancellationTokenSource.CreateLinkedTokenSource(token);
        cutoff.CancelAfter(2400);
        try{
            var drain=child.StandardError.BaseStream.CopyToAsync(Stream.Null,cutoff.Token);
            using var stream=new MemoryStream();
            var buffer=new byte[4096];
            for(int count;(count=await child.StandardOutput.BaseStream.ReadAsync(buffer,cutoff.Token))!=0;){
                if(stream.Length+count>131072)return null;
                stream.Write(buffer,0,count);
            }
            await child.WaitForExitAsync(cutoff.Token);
            await drain;
            if(child.ExitCode!=0)return null;
            using var doc=JsonDocument.Parse(stream.GetBuffer().AsMemory(0,(int)stream.Length),new(){MaxDepth=32});
            return ParseReset(doc.RootElement,key,Json.Now);
        }finally{try{if(!child.HasExited)child.Kill();}catch(InvalidOperationException){}}
    }
    private async Task<Snapshot> WithResetTimes(Snapshot snapshot,string[] ids,long now)
    {
        var reader=CachedReset;
        if(reader==null||ids.Length!=snapshot.Accounts.Length||stop.IsCancellationRequested)return snapshot;
        var keys=new HashSet<string>(ids,StringComparer.Ordinal);
        foreach(var old in resets.Keys.Where(k=>!keys.Contains(k)).ToArray())resets.Remove(old);
        // Limit simultaneous children and spread large pools across polls.
        // A changing history timestamp must not trigger a subprocess every poll.
        var due=Enumerable.Range(0,ids.Length).Where(i=>!resets.TryGetValue(ids[i],out var c)||
            now>=c.Recheck||now-c.Checked>=45_000&&c.Sample!=snapshot.Accounts[i].At)
            .OrderBy(i=>resets.GetValueOrDefault(ids[i])?.Checked??0).Take(12).ToArray();
        using var budget=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        budget.CancelAfter(3000);
        foreach(var batch in due.Chunk(2)){
            if(budget.IsCancellationRequested)break;
            var reads=await Task.WhenAll(batch.Select(async i=>{
                try{return await reader(ids[i],budget.Token);}
                catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception
                    or InvalidOperationException or JsonException or OperationCanceledException or ArgumentException){return null;}
            }));
            for(int j=0;j<batch.Length;j++){
                int index=batch[j];var info=reads[j];
                long next=now+(info==null?90_000L:240_000L);
                foreach(var at in new[]{info?.Five??0L,info?.Week??0L}){
                    if(at>now)next=Math.Min(next,at+1500);
                    else if(at>0)next=Math.Min(next,now+90_000L);
                }
                resets[ids[index]]=new(info,now,next,snapshot.Accounts[index].At);
            }
        }
        return snapshot with{Accounts=snapshot.Accounts.Select((a,i)=>{
            var info=resets.GetValueOrDefault(ids[i])?.Info;
            if(info==null)return a;
            return a with{
                FiveReset=a.Five==null||info.FiveRemaining!=null&&a.Five!=info.FiveRemaining?0:info.Five,
                WeekReset=a.Week==null||info.WeekRemaining!=null&&a.Week!=info.WeekRemaining?0:info.Week
            };
        }).ToArray()};
    }
}
