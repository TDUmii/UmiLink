namespace UmiLink;

// This is a short reconnect window, not a history of the user's messages.
// Only opaque IDs cross the wire. A fresh phone takes its first snapshot as
// a baseline. A reconnecting phone can pick up missed IDs in the same epoch.
internal sealed class TurnCompletions
{
    internal sealed record Item(long Sequence,string Project,string Thread,string Turn);
    internal sealed record Snapshot(string Epoch,long Through,Item[] Items);
    private readonly object gate=new();
    private readonly Queue<(Item Row,long Time)> recent=new();
    private readonly Queue<(string Thread,string Turn)> seen=new();
    private long sequence;
    private string epoch=Json.Id();
    internal bool Finish(string project,string thread,string turn,long now)
    {
        if(project.Length is 0 or >40||!Guid.TryParseExact(thread,"D",out _)||
            turn.Length is <8 or >110||!turn.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_'))return false;
        lock(gate){
            if(seen.Contains((thread,turn)))return false;
            seen.Enqueue((thread,turn));while(seen.Count>512)seen.Dequeue();
            recent.Enqueue((new(++sequence,project,thread,turn),now));
            while(recent.Count>24)recent.Dequeue();
            return true;
        }
    }
    internal Snapshot View(long now,Func<Item,bool> shared)
    {
        lock(gate){
            while(recent.TryPeek(out var row)&&now-row.Time>15*60*1000)recent.Dequeue();
            return new(epoch,sequence,recent.Select(x=>x.Row).Where(shared).ToArray());
        }
    }
    internal void Clear()
    {
        lock(gate){recent.Clear();seen.Clear();sequence=0;epoch=Json.Id();}
    }
}
