using System.Text;
using Windows.Media.Control;
using Playback=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace UmiLink;

// Only text and timing from the current system media session. No thumbnails,
// app/window names, files, playback commands or microphone samples.
internal sealed record TrackInfo(string State,string Title="",string Artist="",int? Position=null,int? Duration=null)
{
    internal static readonly TrackInfo Idle=new("idle"),Unavailable=new("unavailable");
    internal static string Caption(string? raw)
    {
        if(string.IsNullOrWhiteSpace(raw)||raw.Length>4096||raw.Contains('\\')||raw.Contains("://")||
           raw.StartsWith('/')||raw.Contains("data:",StringComparison.OrdinalIgnoreCase))return "";
        var result=new StringBuilder();
        foreach(var rune in raw.EnumerateRunes()){
            if(result.Length+rune.Utf16SequenceLength>160)break;
            if(Rune.IsControl(rune)||Rune.IsWhiteSpace(rune)){
                if(result.Length>0&&result[^1]!=' ')result.Append(' ');
            }else if(rune.Value is not (>=0x202A and <=0x202E or >=0x2066 and <=0x2069))result.Append(rune);
        }
        return result.ToString().Trim();
    }
    internal TrackInfo WithTiming(double elapsed,double length,double age,double speed)
    {
        if(!double.IsFinite(elapsed)||!double.IsFinite(length)||length is <1 or >604800)return this;
        if(State=="playing"&&age is >0 and <604800&&speed is >0 and <=16)elapsed+=age*speed;
        return this with{Position=(int)Math.Clamp(elapsed,0,length),Duration=(int)length};
    }
}
internal sealed class NowPlaying
{
    private readonly object gate=new();
    private Task<TrackInfo>? pending;
    private long deadline;
    private GlobalSystemMediaTransportControlsSessionManager? manager;
    internal Func<Task<TrackInfo>>? Source {get;init;}
    private async Task<TrackInfo> ReadWindows()
    {
        try{
            manager??=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session=manager?.GetCurrentSession();
            if(session==null)return TrackInfo.Idle;
            var info=session.GetPlaybackInfo();
            var state=info.PlaybackStatus switch{Playback.Playing=>"playing",Playback.Paused=>"paused",_=>""};
            if(state=="")return TrackInfo.Idle;
            var meta=await session.TryGetMediaPropertiesAsync();
            string title=TrackInfo.Caption(meta?.Title),artist=TrackInfo.Caption(meta?.Artist);
            if(title=="")return TrackInfo.Idle;
            var song=new TrackInfo(state,title,artist);
            try{
                var t=session.GetTimelineProperties();
                return song.WithTiming((t.Position-t.StartTime).TotalSeconds,(t.EndTime-t.StartTime).TotalSeconds,
                    (DateTimeOffset.UtcNow-t.LastUpdatedTime).TotalSeconds,info.PlaybackRate??1);
            }catch(Exception e)when(e is not OutOfMemoryException){return song;}
        }catch(Exception e)when(e is not OutOfMemoryException){manager=null;return TrackInfo.Unavailable;}
    }
    // At most one query per server, even when the player stops responding.
    // Do not retain a completed result between requests.
    internal async Task<TrackInfo> Read()
    {
        Task<TrackInfo> work;
        long remaining;
        lock(gate){
            if(pending==null||pending.IsCompleted){
                deadline=Environment.TickCount64+2500;
                work=pending=Task.Run(Source??ReadWindows);
                _=work.ContinueWith(done=>{lock(gate)if(pending==done)pending=null;},TaskScheduler.Default);
            }else work=pending;
            remaining=deadline-Environment.TickCount64;
        }
        if(remaining<=0)return TrackInfo.Unavailable;
        try{return await work.WaitAsync(TimeSpan.FromMilliseconds(remaining));}
        catch(Exception e)when(e is not OutOfMemoryException){return TrackInfo.Unavailable;}
    }
}

internal sealed partial class LinkServer
{
    internal NowPlaying Music {get;init;}=new();
    private bool CanShareMusic(Wire w,string revision)=>storage.Current.ShareNowPlaying&&
        storage.Current.ShareMonitor&&CanAdjust(w,revision)&&DirectRoute(w);

    private async Task SendMusic(Wire w,string revision,string rid)
    {
        bool Current()=>w.Open&&w.Monitor.MusicRequest==rid&&CanShareMusic(w,revision);
        if(!Current())return;
        var music=await Music.Read().ConfigureAwait(false);
        if(Current())w.Enqueue(Json.Bytes(new{kind="monitorMusic",scope=w.Monitor.Scope,rid,music}),Current);
    }
}
