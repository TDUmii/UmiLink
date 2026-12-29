using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace UmiLink;

// This is a receipt journal, never a replay queue. The request itself and
// titles stay in memory. Confirmed successes leave only a count on disk.
internal sealed class ThreadJobBook
{
    internal const int OwnerLimit=8,HistoryLimit=48,QueueLimit=3;
    internal const long Lifetime=7L*24*60*60_000;
    internal sealed record Issue(int Index,string Thread,string Project,string Code);
    internal sealed record Job(string Id,string Owner,string Action,string Digest,bool Remote,bool Alert,
        int Total,long Created,long Changed,int Sequence,string Phase,int Success,Issue[] Issues,bool Seen=false,string Reason="",ulong Recorded=0)
    {
        [JsonIgnore] public bool Complete=>Phase is "done" or "stopped";
        [JsonIgnore] public int Finished=>Success+Issues.Count(i=>i.Code!="sending");
        [JsonIgnore] public int Uncertain=>Issues.Count(i=>i.Code=="verify");
    }
    private sealed record FileData(int Schema,Job[] Receipts);
    private readonly object gate=new();
    private readonly string file;
    private readonly Func<long> clock;
    private Job[] jobs=[];
    internal ThreadJobBook(string folder,Func<long>? now=null)
    {
        file=Path.Combine(folder,"thread-receipts.dat");clock=now??(()=>Json.Now);
        if(!File.Exists(file))return;
        var data=Storage.Load(file);
        try{
            var db=JsonSerializer.Deserialize<FileData>(data,Json.Options);
            if(db is not {Schema:1,Receipts:not null}||db.Receipts.Length>HistoryLimit||
               db.Receipts.Any(j=>j is null||j.Issues==null||j.Issues.Any(x=>x==null)||j.Total is <1 or >CodexEngine.MaxThreads||
                 j.Success<0||j.Issues.Length+j.Success>j.Total||!Guid.TryParseExact(j.Id,"D",out _)||j.Action is not ("delete" or "archive" or "unarchive")))
                throw new InvalidDataException();
            jobs=db.Receipts;
        }finally{CryptographicOperations.ZeroMemory(data);}
        // A power loss mid-delete is not proof that the delete failed. Keep
        // the exact in-flight IDs for read-only verification, never dispatch
        // the outstanding portion of a destructive request after a restart.
        if(jobs.Any(j=>!j.Complete||j.Changed<clock()-Lifetime))
            Commit(jobs.Select(j=>j.Complete?j:Next(j with{Phase="stopped",Reason="restart",Seen=false,
                Issues=j.Issues.Select(i=>i.Code=="sending"?i with{Code="verify"}:i).ToArray()})));
    }
    private Job Next(Job current)=>current with{Changed=clock(),Sequence=current.Sequence+1};
    private void Commit(IEnumerable<Job> source)
    {
        var keep=source.Where(j=>!j.Complete||j.Changed>=clock()-Lifetime)
            .OrderBy(j=>j.Complete).ThenByDescending(j=>j.Changed)
            .GroupBy(j=>j.Owner).SelectMany(g=>g.Take(OwnerLimit))
            .OrderBy(j=>j.Complete).ThenByDescending(j=>j.Changed).Take(HistoryLimit).ToArray();
        var bytes=Json.Bytes(new FileData(1,keep));
        try{Storage.Save(file,bytes);}finally{CryptographicOperations.ZeroMemory(bytes);}
        jobs=keep;
    }
    internal static string Fingerprint(string action,CodexEngine.ThreadChoice[] items)=>
        Convert.ToHexString(SHA256.HashData(Json.Bytes(new{action,items})));
    internal Job? Find(string owner,string id)
    {
        lock(gate)return jobs.FirstOrDefault(j=>j.Owner==owner&&j.Id==id);
    }
    internal Job[] View(string owner)
    {
        lock(gate){
            if(jobs.Any(j=>j.Complete&&j.Changed<clock()-Lifetime))Commit(jobs);
            return jobs.Where(j=>j.Owner==owner).ToArray();
        }
    }
    internal (Job Item,bool Fresh) Create(string owner,string id,string action,CodexEngine.ThreadChoice[] items,bool remote,bool alert)
    {
        lock(gate){
            var digest=Fingerprint(action,items);
            if(jobs.FirstOrDefault(j=>j.Id==id) is {} existing){
                if(existing.Owner!=owner||existing.Action!=action||existing.Digest!=digest)throw new InvalidOperationException("Mã thao tác đã được dùng.");
                return(existing,false);
            }
            if(jobs.Any(j=>!j.Complete&&j.Owner==owner&&j.Digest==digest))throw new InvalidOperationException("Danh sách này đang được xử lý.");
            if(jobs.Count(j=>!j.Complete)>=QueueLimit)throw new InvalidOperationException("PC đã nhận 3 nhóm. Hãy đợi một nhóm hoàn tất.");
            long now=clock();
            var job=new Job(id,owner,action,digest,remote,alert,items.Length,now,now,1,"waiting",0,[]);
            Commit(jobs.Prepend(job));return(job,true);
        }
    }
    private Job? Change(string owner,string id,Func<Job,Job> edit)
    {
        lock(gate){
            var old=Find(owner,id);
            if(old==null)return null;
            var next=edit(old);
            if(ReferenceEquals(old,next))return old;
            next=Next(next);
            if(next.Success<old.Success||next.Success+next.Issues.Length>next.Total||next.Issues.Select(i=>i.Index).Distinct().Count()!=next.Issues.Length)
                throw new InvalidOperationException("Kết quả không khớp danh sách.");
            Commit(jobs.Select(j=>j.Id==id?next:j));
            return next;
        }
    }
    internal Job? Start(Job job)=>Change(job.Owner,job.Id,j=>j.Phase=="waiting"?j with{Phase="running"}:j);
    internal Job? Stop(string owner,string id,string reason="user")=>Change(owner,id,j=>j.Complete||j.Phase=="stopping"?j:
        j with{Phase=j.Phase=="waiting"?"stopped":"stopping",Reason=reason,Seen=false});
    internal Job? Begin(Job job,int index,CodexEngine.ThreadChoice item)=>Change(job.Owner,job.Id,j=>
        j.Phase!="running"||index<0||index>=j.Total||(j.Recorded&(1UL<<index))!=0||j.Issues.Any(i=>i.Index==index)?j:
        j with{Issues=[..j.Issues,new Issue(index,item.Thread,item.Project,"sending")]});
    internal Job? Result(Job job,int index,CodexEngine.ThreadChoice item,string code)=>Change(job.Owner,job.Id,j=>{
        if(j.Complete||j.Phase=="waiting"||index<0||index>=j.Total||(j.Recorded&(1UL<<index))!=0)return j;
        if(code==""&&!j.Issues.Any(i=>i.Index==index&&i.Thread==item.Thread&&i.Project==item.Project&&i.Code=="sending"))
            throw new InvalidOperationException("Chưa ghi nhận mục đang xử lý.");
        var issues=j.Issues.Where(i=>i.Index!=index).ToList();
        if(code!="")issues.Add(new Issue(index,item.Thread,item.Project,code));
        return j with{Recorded=j.Recorded|(1UL<<index),Issues=issues.ToArray(),Success=j.Success+(code==""?1:0)};
    });
    internal Job? Finish(Job job,string reason="")=>Change(job.Owner,job.Id,j=>{
        if(j.Complete)return j;
        var problems=j.Issues.Select(i=>i.Code=="sending"?i with{Code="verify"}:i).ToArray();
        var stopped=j.Success+problems.Length<j.Total;
        return j with{Phase=stopped?"stopped":"done",Seen=false,Issues=problems,
            Reason=!stopped?"":j.Reason!=""?j.Reason:reason==""?"interrupted":reason};
    });
    internal Job? Confirm(Job job,Issue issue)=>Change(job.Owner,job.Id,j=>
        issue.Code!="verify"||!j.Issues.Contains(issue)?j:
        j with{Issues=j.Issues.Where(i=>i!=issue).ToArray(),Success=j.Success+1});
    internal Job? Seen(string owner,string id)=>Change(owner,id,j=>!j.Complete||j.Seen?j:j with{Seen=true});
    internal void Revoke(string owner,bool remoteOnly)
    {
        lock(gate){
            bool Match(Job j)=>j.Owner==owner&&(!remoteOnly||j.Remote);
            if(jobs.Any(Match))Commit(jobs.Where(j=>!Match(j)));
        }
    }
    internal Job[] Running()
    {
        lock(gate)return jobs.Where(j=>!j.Complete).ToArray();
    }
}
