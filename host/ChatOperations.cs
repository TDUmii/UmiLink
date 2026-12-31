namespace UmiLink;

// A submission, stop or answer waits only for earlier operations on its
// own chat. Changes to project access and the library form a barrier: they
// wait for all admitted chats and later sends must observe the new policy.
internal sealed class ChatOperations
{
    private readonly object sync=new();
    private readonly Dictionary<string,Task> tails=new(StringComparer.OrdinalIgnoreCase);
    private Task barrier=Task.CompletedTask;
    internal bool Busy {get {lock(sync)return tails.Count!=0||!barrier.IsCompleted;}}
    private sealed class Lease(ChatOperations owner,string key,TaskCompletionSource done):IDisposable
    {
        public void Dispose()
        {
            lock(owner.sync){
                if(key!=""&&owner.tails.GetValueOrDefault(key)==done.Task)owner.tails.Remove(key);
                done.TrySetResult();
            }
        }
    }

    internal async Task<IDisposable> Enter(string thread="",CancellationToken stop=default)
    {
        stop.ThrowIfCancellationRequested();
        Task before;
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock(sync){
            if(thread==""){
                before=tails.Count==0?barrier:Task.WhenAll(tails.Values.Append(barrier));
                tails.Clear();barrier=done.Task;
            }else{
                before=tails.GetValueOrDefault(thread,barrier);
                tails[thread]=done.Task;
            }
        }
        var lease=new Lease(this,thread,done);
        try{
            await before.WaitAsync(stop).ConfigureAwait(false);
            stop.ThrowIfCancellationRequested();
            return lease;
        }catch(OperationCanceledException){
            // Never let cancellation of a waiter overtake its predecessor.
            _=before.ContinueWith(_=>lease.Dispose(),CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
            throw;
        }
    }
}
