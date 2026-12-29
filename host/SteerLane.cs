namespace UmiLink;

// Preserve the order in which follow-ups arrive. This gate only waits for the
// previous input operation on the same chat, never for model generation.
internal sealed class SteerLane
{
    private sealed record Slot(Task Last,int Count);
    private readonly Dictionary<string,Slot> lanes=new();
    private readonly object sync=new();
    internal bool Any{get{lock(sync)return lanes.Count>0;}}
    internal bool Busy(string thread){lock(sync)return lanes.ContainsKey(thread);}
    internal Task<string>? TryRun(string thread,Func<Task<string>> add)
    {
        lock(sync){
            lanes.TryGetValue(thread,out var previous);
            if(previous is {Count:>=6}||previous==null&&lanes.Count>=12)return null;
            var next=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            lanes[thread]=new(next.Task,(previous?.Count??0)+1);
            _=Task.Run(async()=>{
                string outcome="review";
                try{
                    if(previous!=null)await previous.Last.ConfigureAwait(false);
                    outcome=await add().ConfigureAwait(false);
                }
                catch(Exception){/* A lost receipt must never trigger an automatic resend. */}
                finally{
                    lock(sync){
                        var lane=lanes[thread];
                        if(lane.Count==1)lanes.Remove(thread);
                        else lanes[thread]=lane with{Count=lane.Count-1};
                        next.TrySetResult(outcome);
                    }
                }
            });
            return next.Task;
        }
    }
}
