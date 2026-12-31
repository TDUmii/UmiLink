namespace UmiLink;

// The PC owns delivery. An authenticated device can see and modify only its own
// records. The Windows dashboard can also manage jobs on this PC. The phone
// supplies neither an owner nor a file or workspace path.
internal sealed class MessageSchedule
{
    internal const long Grace=10_000, Horizon=366L*24*60*60_000;
    internal const int Limit=24, TextLimit=12_000;
    internal sealed record Job(string Id,string Owner,string Project,string Path,string Thread,
        string Text,long Due,string Revision,bool Remote,string State="waiting",long Changed=0,long Sent=0,
        string QueueId="",string ExpectedTurn="");

    // Successful jobs leave the schedule in the same encrypted write as
    // their acknowledgement. A receipt cannot recreate or replay a job.
    internal sealed record Receipt(string Id,string Owner,bool Remote,string State,long Due,long Changed);
    private sealed record Ledger(int Schema,Job[] Jobs,Receipt[] Confirmed);
    private Receipt[] confirmed=[];
    private readonly object gate=new();
    private readonly string file;
    private Job[] jobs;
    private readonly Func<long> time;
    internal MessageSchedule(string directory,Func<long>? clock=null)
    {
        file=System.IO.Path.Combine(directory,"scheduled-messages.dat");
        time=clock??(()=>Json.Now);
        jobs=[];
        if(File.Exists(file)){
            var data=Storage.Load(file);
            try{
                using var json=JsonDocument.Parse(data);
                if(json.RootElement.ValueKind==JsonValueKind.Array){
                    // 1.6 and 1.7.0 kept successful jobs in the list. They
                    // have already been acknowledged, so do not notify again.
                    jobs=json.RootElement.Deserialize<Job[]>(Json.Options)??throw new InvalidDataException();
                }else{
                    var ledger=json.RootElement.Deserialize<Ledger>(Json.Options);
                    if(ledger is not {Schema:2,Jobs:not null,Confirmed:not null})throw new InvalidDataException();
                    jobs=ledger.Jobs;confirmed=ledger.Confirmed;
                }
                if(jobs.Any(j=>j==null)||confirmed.Any(r=>r==null||r.State is not ("accepted" or "steered")))throw new InvalidDataException();
            }finally{Array.Clear(data);}
        }
        var booted=time();
        // A crash after the send was claimed must never produce a second send.
        if(jobs.Any(j=>Done(j)||j.State=="sending"||j.State=="waiting"&&j.Due<=booted))
            Commit(jobs.Where(j=>!Done(j)).Select(j=>j.State=="sending"?Status(j,"review"):
                j.State=="waiting"&&j.Due<=booted?Status(j,"expired"):j));
        Prune();
    }
    private static bool Done(Job j)=>j.State is "accepted" or "steered";
    private Job Status(Job job,string state)=>job with {State=state,Changed=time(),Revision=Json.Id()};
    private void Commit(IEnumerable<Job> next,IEnumerable<Receipt>? receipts=null)
    {
        var rows=next.ToArray();
        var notices=receipts?.ToArray()??confirmed;
        var data=Json.Bytes(new Ledger(2,rows,notices));
        try{Storage.Save(file,data);}finally{Array.Clear(data);}
        jobs=rows;confirmed=notices;
    }
    internal (Job[] Rows,Receipt[] Confirmed) Snapshot(string owner)
    {
        lock(gate)return (View(owner),confirmed.Where(r=>owner==CodexEngine.WindowsOwner||r.Owner==owner).ToArray());
    }
    internal Job[] View(string owner)
    {
        lock(gate)return jobs.Where(j=>owner==CodexEngine.WindowsOwner||j.Owner==owner).OrderBy(j=>j.Due).ToArray();
    }
    internal bool HasUnconfirmed(string thread)
    {
        lock(gate)return jobs.Any(j=>j.Thread==thread&&j.State is "queued" or "review");
    }
    internal bool HasPending(string thread)
    {
        lock(gate)return jobs.Any(j=>j.Thread==thread&&j.State is "waiting" or "sending" or "queued");
    }
    internal bool ForgetFinished(string thread)
    {
        lock(gate){
            if(!jobs.Any(j=>j.Thread==thread)||HasPending(thread))return false;
            Commit(jobs.Where(j=>j.Thread!=thread));return true;
        }
    }
    internal void Prune()
    {
        lock(gate){
            long cutoff=time()-7L*24*60*60_000;
            if(confirmed.Any(r=>r.Changed<cutoff)||jobs.Any(j=>j.State is not ("waiting" or "sending")&&j.Changed<cutoff))
                Commit(jobs.Where(j=>j.State is "waiting" or "sending"||j.Changed>=cutoff),confirmed.Where(r=>r.Changed>=cutoff));
        }
    }
    internal static void Validate(long now,long due,string text)
    {
        if(string.IsNullOrWhiteSpace(text)||text.Length>TextLimit)
            throw new InvalidOperationException("Tin hẹn gửi cần từ 1 đến 12.000 ký tự.");
        if(due<now+5_000||due>now+Horizon)
            throw new InvalidOperationException("Chọn giờ trong tương lai, cách hiện tại ít nhất 5 giây và tối đa một năm.");
    }
    internal Job Store(string owner,Folder folder,string thread,string text,long due,string requestId,bool remote,string edit="",string revision="")
    {
        lock(gate)
        {
            if(!Guid.TryParseExact(requestId,"D",out _)||!Guid.TryParseExact(thread,"D",out _))
                throw new InvalidOperationException("Hãy mở lại cuộc trò chuyện rồi thử lại.");
            var now=time();
            text=text.Trim();
            Validate(now,due,text);
            if(edit=="")
            {
                var existing=jobs.FirstOrDefault(j=>j.Id==requestId);
                if(existing!=null){
                    if(existing.Owner==owner&&existing.Project==folder.Id&&existing.Thread==thread&&existing.Due==due&&existing.Text==text)return existing;
                    throw Stale();
                }
                if(confirmed.Any(r=>r.Id==requestId))throw Stale();
                if(jobs.Count(j=>j.Owner==owner)>=Limit||jobs.Length>=128)
                    throw new InvalidOperationException("Danh sách hẹn gửi đã đầy. Hãy xóa bớt tin cũ.");
                var entry=new Job(requestId,owner,folder.Id,folder.Path,thread,text,due,Json.Id(),remote,Changed:now);
                Commit(jobs.Append(entry));return entry;
            }
            var old=jobs.FirstOrDefault(j=>j.Id==edit&&j.Owner==owner&&j.Thread==thread&&j.Project==folder.Id&&j.Revision==revision);
            if(old==null||old.State is "sending" or "review" or "queued" or "accepted" or "steered"||!string.Equals(old.Path,folder.Path,StringComparison.OrdinalIgnoreCase))throw Stale();
            var updated=Status(old with {Text=text,Due=due,Remote=old.Remote||remote,Sent=0},"waiting");
            Commit(jobs.Select(j=>j.Id==edit?updated:j));return updated;
        }
    }
    private static InvalidOperationException Stale()=>new("Tin hẹn đã thay đổi hoặc đang gửi. Hãy kiểm tra lại danh sách.");
    internal void Cancel(string owner,string id,string revision)
    {
        lock(gate){
            if(!jobs.Any(j=>j.Owner==owner&&j.Id==id&&j.Revision==revision&&j.State!="sending"))throw Stale();
            Commit(jobs.Where(j=>j.Id!=id));
        }
    }
    internal void Revoke(string owner,bool remoteOnly=false)
    {
        lock(gate){
            bool Match(Job j)=>j.Owner==owner&&(!remoteOnly||j.Remote);
            bool Notice(Receipt r)=>r.Owner==owner&&(!remoteOnly||r.Remote);
            if(jobs.Any(Match)||confirmed.Any(Notice))Commit(jobs.Where(j=>!Match(j)),confirmed.Where(r=>!Notice(r)));
        }
    }
    internal void Restrict(Func<Job,bool> allowed)
    {
        lock(gate){
            if(jobs.Any(j=>j.State=="waiting"&&!allowed(j)))
                Commit(jobs.Select(j=>j.State=="waiting"&&!allowed(j)?Status(j,"blocked"):j));
        }
    }
    internal int NextCheck()
    {
        lock(gate){
            var now=time();
            var due=long.MaxValue;
            foreach(var job in jobs)if(job.State=="waiting")due=Math.Min(due,job.Due);
            // Recheck the wall clock after suspend or a clock adjustment.
            return due==long.MaxValue?30000:(int)Math.Clamp(due-now,50,1000);
        }
    }
    // Select at most one input per chat in a pass. OrderBy is stable, so
    // equal deadlines in the same chat retain their creation order.
    internal Job[] Ready()
    {
        lock(gate){
            var now=time();
            return jobs.Where(j=>j.State=="waiting"&&j.Due<=now).OrderBy(j=>j.Due).DistinctBy(j=>j.Thread).ToArray();
        }
    }
    internal bool HasDueInput(string thread)
    {
        lock(gate)return jobs.Any(j=>j.Thread==thread&&(j.State=="sending"||j.State=="waiting"&&j.Due<=time()));
    }
    internal Job? Claim(Job job,bool authorized)
    {
        lock(gate){
            if(job.State!="waiting"||!jobs.Contains(job)||job.Due>time())return null;
            var next=Status(job,!authorized?"blocked":time()-job.Due>Grace?"expired":"sending");
            Commit(jobs.Select(j=>j.Id==job.Id?next:j));
            return next.State=="sending"?next:null;
        }
    }
    internal bool Sending(Job job){lock(gate)return job.State=="sending"&&jobs.Contains(job);}
    internal bool Queued(string id,string queueId)
    {
        lock(gate)return !string.IsNullOrEmpty(queueId)&&jobs.Any(j=>j.Id==id&&j.State=="queued"&&j.QueueId==queueId);
    }
    internal void Finish(Job job,string result,string queueId="",string expectedTurn="")
    {
        lock(gate){
            if(!Sending(job))return;
            bool received=result is "accepted" or "queued" or "steered";
            var next=Status(received?job with{Text="",Sent=time(),QueueId=queueId,ExpectedTurn=expectedTurn}:job,result);
            SaveResult(next);
        }
    }
    private void SaveResult(Job next)
    {
        if(!Done(next)){Commit(jobs.Select(j=>j.Id==next.Id?next:j));return;}
        var notice=new Receipt(next.Id,next.Owner,next.Remote,next.State,next.Due,next.Changed);
        var keep=confirmed.Prepend(notice).GroupBy(r=>r.Owner).SelectMany(g=>g.Take(Limit))
            .OrderByDescending(r=>r.Changed).Take(128);
        Commit(jobs.Where(j=>j.Id!=next.Id),keep);
    }
    internal bool CheckReceipt(Job original,string state)
    {
        lock(gate){
            if(original.State is not ("queued" or "review")||!jobs.Contains(original)||
                state is not ("accepted" or "steered" or "review")||original.State==state)return false;
            var next=Status(original,state);
            SaveResult(Done(next)?next with{Text="",Sent=next.Sent==0?time():next.Sent}:next);
            return true;
        }
    }
    internal bool ExpireOverdue()
    {
        lock(gate){
            var cutoff=time()-Grace;
            if(!jobs.Any(j=>j.State=="waiting"&&j.Due<cutoff))return false;
            Commit(jobs.Select(j=>j.State=="waiting"&&j.Due<cutoff?Status(j,"expired"):j));
            return true;
        }
    }
}
