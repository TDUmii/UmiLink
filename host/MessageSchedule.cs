namespace UmiLink;

// The PC owns delivery. An authenticated device can see and modify only its own
// records. The Windows dashboard can also manage jobs on this PC. The phone
// supplies neither an owner nor a file or workspace path.
internal sealed class MessageSchedule
{
    internal const long Grace=15*60_000, Horizon=366L*24*60*60_000;
    internal const int Limit=24, TextLimit=12_000;
    internal sealed record Job(string Id,string Owner,string Project,string Path,string Thread,
        string Text,long Due,string Revision,bool Remote,string State="waiting",long Changed=0);

    private readonly object gate=new();
    private readonly string file;
    private Job[] jobs;
    private readonly Func<long> time;
    internal MessageSchedule(string directory,Func<long>? clock=null)
    {
        file=System.IO.Path.Combine(directory,"scheduled-messages.dat");
        time=clock??(()=>Json.Now);
        jobs=File.Exists(file)?JsonSerializer.Deserialize<Job[]>(Storage.Load(file),Json.Options)??throw new InvalidDataException():[];
        // A process may have stopped between Codex accepting a message and our
        // receipt being saved. Never retry such an entry automatically.
        if(jobs.Any(j=>j.State=="sending"))
            Commit(jobs.Select(j=>j.State=="sending"?Status(j,"review"):j));
        Prune();
    }
    private Job Status(Job job,string state)=>job with {State=state,Changed=time(),Revision=Json.Id()};
    private void Commit(IEnumerable<Job> next)
    {
        var rows=next.ToArray();
        Storage.Save(file,Json.Bytes(rows));
        jobs=rows;
    }
    internal Job[] View(string owner)
    {
        lock(gate)return jobs.Where(j=>owner==CodexEngine.WindowsOwner||j.Owner==owner).OrderBy(j=>j.Due).ToArray();
    }
    internal void Prune()
    {
        lock(gate){
            long cutoff=time()-7L*24*60*60_000;
            if(jobs.Any(j=>j.State is not ("waiting" or "sending")&&j.Changed<cutoff))
                Commit(jobs.Where(j=>j.State is "waiting" or "sending"||j.Changed>=cutoff));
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
                if(jobs.Count(j=>j.Owner==owner)>=Limit||jobs.Length>=128)
                    throw new InvalidOperationException("Danh sách hẹn gửi đã đầy. Hãy xóa bớt tin cũ.");
                var entry=new Job(requestId,owner,folder.Id,folder.Path,thread,text,due,Json.Id(),remote,Changed:now);
                Commit(jobs.Append(entry));return entry;
            }
            var old=jobs.FirstOrDefault(j=>j.Id==edit&&j.Owner==owner&&j.Thread==thread&&j.Project==folder.Id&&j.Revision==revision);
            if(old==null||old.State is "sending" or "review"||!string.Equals(old.Path,folder.Path,StringComparison.OrdinalIgnoreCase))throw Stale();
            var updated=Status(old with {Text=text,Due=due,Remote=old.Remote||remote},"waiting");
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
            if(jobs.Any(Match))Commit(jobs.Where(j=>!Match(j)));
        }
    }
    internal void Restrict(Func<Job,bool> allowed)
    {
        lock(gate){
            if(jobs.Any(j=>j.State=="waiting"&&!allowed(j)))
                Commit(jobs.Select(j=>j.State=="waiting"&&!allowed(j)?Status(j,"blocked"):j));
        }
    }
    internal Job? Due(Func<string,bool>? canQueue=null)
    {
        lock(gate)return jobs.Where(j=>j.State=="waiting"&&j.Due<=time()&&(canQueue==null||canQueue(j.Thread)||time()-j.Due>Grace)).MinBy(j=>j.Due);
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
    internal void Finish(Job job,string result)
    {
        lock(gate){
            if(!Sending(job))return;
            if(result=="accepted")Commit(jobs.Where(j=>j.Id!=job.Id));
            else Commit(jobs.Select(j=>j.Id==job.Id?Status(job,result):j));
        }
    }
}
