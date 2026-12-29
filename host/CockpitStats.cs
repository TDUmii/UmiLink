using System.Diagnostics;
using System.Text;
using Microsoft.Data.Sqlite;

namespace UmiLink;

// Strictly read-only. Never open account JSON, app tokens, request payloads or emails.
internal sealed partial class CockpitStats : IDisposable
{
    internal record Entry(int Position,int? Five,int? Week,long At,long FiveReset=0,long WeekReset=0);
    internal record Snapshot(bool Available,string Source,int Members,int Loaded,int? Five,int? Week,double? Speed,
        long SpeedAt,long Updated,Entry[] Accounts,string Message,long FiveReset=0,long WeekReset=0);
    private readonly string path;
    private readonly CancellationTokenSource stop = new();
    private string[] members=[];
    private long refresh,personalAt;
    private int invalidate=1;
    private Snapshot? personal;
    internal Func<Task<Snapshot?>>? Personal {get;set;}
    internal void Recheck()=>Interlocked.Exchange(ref invalidate,1);
    private volatile Snapshot latest=Missing("Đang đọc hạn mức…");
    private string previous="";
    public event Action<object>? Updated;
    public CockpitStats(string? root=null)
    {
        path=root??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".cockpit_tools");
        if(root==null)CachedReset=ReadCachedReset;
    }
    public object View()=>new {kind="quota",quota=latest};
    private static Snapshot Missing(string message)=>new(false,"",0,0,null,null,null,0,0,[],message);
    private SqliteConnection Open(string file)
    {
        string full=Path.Combine(path,file);
        if(!File.Exists(full))throw new FileNotFoundException();
        var conn=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=full,Mode=SqliteOpenMode.ReadOnly,Pooling=false,DefaultTimeout=1}.ToString());
        conn.Open();
        using var safe=conn.CreateCommand();safe.CommandText="PRAGMA query_only = ON; PRAGMA trusted_schema = OFF;";safe.ExecuteNonQuery();
        return conn;
    }
    private async Task<string[]> Members()
    {
        var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Cockpit Tools","cockpit-cli-bundled.exe");
        if(!File.Exists(exe))return [];
        var psi=new ProcessStartInfo(exe){CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8};
        foreach(var arg in new[]{"--json","api-service","members"})psi.ArgumentList.Add(arg);
        using var proc=Process.Start(psi)!;
        var output=proc.StandardOutput.ReadToEndAsync();
        var errors=proc.StandardError.ReadToEndAsync();
        using var limit=new CancellationTokenSource(4000);
        try {await proc.WaitForExitAsync(limit.Token);}catch {try{proc.Kill();}catch{}return [];}
        await errors;
        if(proc.ExitCode!=0)return [];
        using var json=JsonDocument.Parse(await output);
        return json.RootElement.EnumerateArray().Where(m=>m.Str("mode")=="codex"&&!m.Is("paused"))
            .Select(m=>m.Str("sourceAccountId",170) is {Length:>0} key?key:m.Str("accountId",170))
            .Where(s=>s.Length>0).Distinct().Take(500).ToArray();
    }
    internal Snapshot Read(string[] pool)=>Read(pool,out _);
    private Snapshot Read(string[] pool,out string[] accounts)
    {
        accounts=[];
        if(!Directory.Exists(path)||!File.Exists(Path.Combine(path,"codex-quota-history-v1.sqlite")))
            return Missing("Chưa tìm thấy dữ liệu Cockpit Tools trên PC.");
        var ids=new List<string>();
        using(var db=Open("codex_accounts.sqlite"))
        using(var names=db.CreateCommand())
        {
            names.CommandText="SELECT account_id FROM summaries WHERE source=0 ORDER BY position LIMIT 500";
            using var r=names.ExecuteReader();
            while(r.Read())if(!r.IsDBNull(0))ids.Add(r.GetString(0));
        }
        var group=ids.Intersect(pool,StringComparer.Ordinal).ToArray();
        bool all=group.Length==0;
        if(all)group=ids.Distinct().ToArray();
        if(group.Length==0)return Missing("Chưa có tài khoản Codex.");
        accounts=group;
        List<Entry> rows=[];
        using(var db=Open("codex-quota-history-v1.sqlite"))
        using(var cmd=db.CreateCommand())
        {
            cmd.CommandText="SELECT short_remaining,weekly_remaining,observed_at FROM quota_samples WHERE account_id=$id ORDER BY observed_at DESC LIMIT 1";
            var key=cmd.Parameters.Add("$id",SqliteType.Text);
            for(int i=0;i<group.Length;i++)
            {
                key.Value=group[i];
                using var r=cmd.ExecuteReader();
                if(!r.Read()) {rows.Add(new(i+1,null,null,0));continue;}
                int? Percentage(int j)=>r.IsDBNull(j)?null:r.GetInt32(j) is >=0 and <=100 ? r.GetInt32(j) : null;
                rows.Add(new(i+1,Percentage(0),Percentage(1),r.GetInt64(2)));
            }
        }
        double? speed=null;long at=0;
        try
        {
            using var db=Open("codex_local_access_logs.sqlite");
            using var cmd=db.CreateCommand();
            cmd.CommandText="SELECT output_tokens,output_generation_ms,timestamp FROM request_logs WHERE success=1 AND output_generation_ms>0 AND output_tokens>0 ORDER BY id DESC LIMIT 1";
            using var r=cmd.ExecuteReader();
            if(r.Read()){speed=Math.Round(r.GetInt64(0)*1000d/r.GetInt64(1),1);at=r.GetInt64(2);}
        }
        catch(SqliteException){}catch(FileNotFoundException){}
        var loaded=rows.Count(a=>a.Five!=null||a.Week!=null);
        return new(loaded>0,all?"all":"pool",group.Length,loaded,rows.Any(a=>a.Five.HasValue)?rows.Sum(a=>a.Five):null,
            rows.Any(a=>a.Week.HasValue)?rows.Sum(a=>a.Week):null,speed,at,rows.Max(a=>a.At),rows.ToArray(),
            loaded>0?"":"Cockpit chưa có mẫu hạn mức cho nhóm này.");
    }
    internal async Task<Snapshot> Resolve(long now)
    {
        Snapshot? aggregate=null;
        string[] accounts=[];
        try{aggregate=Read(members,out accounts);}catch(Exception e) when(e is IOException or SqliteException or UnauthorizedAccessException or InvalidCastException or OverflowException){}
        if(aggregate is {Available:true}){
            personal=null;personalAt=0;
            return await WithResetTimes(aggregate,accounts,now);
        }
        resets.Clear();
        if(Personal==null)return aggregate??Missing("Chưa đọc được hạn mức.");
        bool changed=Interlocked.Exchange(ref invalidate,0)!=0;
        // Only a single local request per refresh. A login change invalidates
        // the last account immediately. Never use the previous user's quota.
        if(changed||now>=personalAt){
            personal=null;
            personalAt=now+90000;
            try{personal=await Personal();}catch(Exception){}
            if(Volatile.Read(ref invalidate)!=0)personal=null;
        }
        return personal??Missing("Codex chưa cung cấp hạn mức cho tài khoản đang dùng.");
    }
    public async Task Watch()
    {
        while(!stop.IsCancellationRequested)
        {
            try
            {
                if(Json.Now>=refresh)
                {
                    refresh=Json.Now+90000;
                    try {if(Directory.Exists(path))members=await Members();}catch{}
                }
                latest=await Resolve(Json.Now);
                string key=JsonSerializer.Serialize(latest,Json.Options);
                if(key!=previous){previous=key;Updated?.Invoke(View());}
            }
            catch(Exception)
            {
                if(latest.Available){latest=latest with {Message="Đang hiển thị lần đọc gần nhất."};Updated?.Invoke(View());}
                else {latest=Missing("Chưa đọc được hạn mức. Umi Link sẽ thử lại.");Updated?.Invoke(View());}
            }
            try{await Task.Delay(latest.Available?4800:6500,stop.Token);}catch(OperationCanceledException){return;}
        }
    }
    public void Dispose()=>stop.Cancel();
}
