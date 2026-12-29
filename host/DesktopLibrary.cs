using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace UmiLink;

// The app-server is authoritative for conversations. Only display metadata missing
// from thread/list is read from the desktop app's local preferences and project index.
internal sealed class DesktopLibrary
{
    internal sealed record Group(string Id,string Name,string[] Roots,bool Pinned=false,string ServerId="");
    internal sealed record Section(string Id,string Name);
    internal sealed record Layout(Group[] Groups,Dictionary<string,string> Assignments,HashSet<string> Unfiled,
        HashSet<string> Pinned,Dictionary<string,int> Positions,Section[] Sections);
    internal sealed record Row(string Id,string Title,long Updated,bool Own,string Model,string Project,
        string Group,string Section,string SectionName,bool Pinned,int Position,bool Archived,string Effort="");
    internal sealed record Item(string Id,string Name,string Project,bool Pinned);
    internal sealed record Result(Item[] Groups,Section[] Sections,Row[] Rows,Folder[] Folders,string Cursor);
    public static string Home => Environment.GetEnvironmentVariable("CODEX_HOME") is string s && CodexEngine.IsLocal(s)
        ? s : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
    private static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
    private static string[] Values(JsonElement obj,string field) =>
        obj.Values(field).Where(v=>v.ValueKind==JsonValueKind.String).Select(v=>v.GetString()!).Where(v=>v.Length>0&&v.Length<4096).ToArray();
    private static string[] Roots(JsonElement obj) => Values(obj,"rootPaths").Select(CodexEngine.Normalize)
        .Where(CodexEngine.IsLocal).Distinct(Paths).ToArray();
    internal static Layout Read(string home)
    {
        var projects=new List<Group>();
        var sections=new List<Section>();
        var assignments=new Dictionary<string,string>();
        var unfiled=new HashSet<string>();
        var pins=new HashSet<string>();
        var positions=new Dictionary<string,int>();
        try
        {
            using var file=new FileStream(Path.Combine(home,".codex-global-state.json"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(file.Length>64*1024*1024)throw new InvalidDataException();
            using var doc=JsonDocument.Parse(file,new JsonDocumentOptions{MaxDepth=180});
            var root=doc.RootElement;
            var index=root.Get("local-projects");
            var sticky=Values(root,"pinned-project-ids").ToHashSet();
            if(index.ValueKind==JsonValueKind.Object)
            {
                var order=Values(root,"project-order").Concat(index.EnumerateObject().Select(p=>p.Name)).Distinct();
                foreach(var id in order.OrderByDescending(id=>sticky.Contains(id)))
                {
                    var p=index.Get(id);var roots=Roots(p);
                    if(roots.Length==0||id.Length>100)continue;
                    var name=Json.SafeName(p.Str("name"));
                    projects.Add(new(id,name==""?Path.GetFileName(roots[0]):name,roots,sticky.Contains(id)));
                }
            }
            unfiled.UnionWith(Values(root,"projectless-thread-ids"));
            pins.UnionWith(Values(root,"pinned-thread-ids"));
            var groups=root.Get("thread-project-assignments");
            if(groups.ValueKind==JsonValueKind.Object)
                foreach(var pair in groups.EnumerateObject())
                    if(pair.Value.Str("projectKind")=="local") assignments[pair.Name]=pair.Value.Str("projectId",100);
            var orders=root.Get("sidebar-project-thread-orders");
            if(orders.ValueKind==JsonValueKind.Object)
                foreach(var entry in orders.EnumerateObject())
                {
                    var rank=0;
                    foreach(var id in Values(orders,entry.Name))positions[id]=rank++;
                }
        }
        catch(Exception e) when(e is IOException or JsonException or UnauthorizedAccessException or InvalidDataException) {}
        try
        {
            var state=Directory.EnumerateFiles(home,"state_*.sqlite").Where(f=>int.TryParse(Path.GetFileNameWithoutExtension(f)[6..],out _))
                .OrderByDescending(f=>int.Parse(Path.GetFileNameWithoutExtension(f)[6..])).FirstOrDefault();
            if(state!=null)
            {
                using var db=new SqliteConnection(new SqliteConnectionStringBuilder{
                    DataSource=state,Mode=SqliteOpenMode.ReadOnly,Pooling=false,DefaultTimeout=1}.ToString());
                db.Open();
                void Query(string sql,Action<SqliteDataReader> use)
                {
                    using var command=db.CreateCommand();command.CommandText=sql;
                    try{using var r=command.ExecuteReader();while(r.Read())use(r);}catch(SqliteException){}
                }
                Query("PRAGMA query_only=ON; PRAGMA trusted_schema=OFF;",_=>{});
                var roots=new Dictionary<string,List<string>>();
                var names=new Dictionary<string,string>();
                Query("SELECT p.id,p.name,r.path FROM projects p JOIN project_roots r ON p.id=r.project_id ORDER BY p.position,r.position",r=>
                {
                    if(r.IsDBNull(0)||r.IsDBNull(2))return;
                    var id=r.GetString(0);var path=CodexEngine.Normalize(r.GetString(2));
                    if(!CodexEngine.IsLocal(path))return;
                    if(!roots.ContainsKey(id)){roots[id]=[];names[id]=r.IsDBNull(1)?"":Json.SafeName(r.GetString(1));}
                    roots[id].Add(path);
                });
                foreach(var (id,paths) in roots)
                {
                    var i=projects.FindIndex(g=>g.Id==id||g.ServerId==""&&g.Roots.Intersect(paths,Paths).Any());
                    if(i>=0)projects[i]=projects[i] with {ServerId=id};
                    else projects.Add(new(id,names[id]==""?Path.GetFileName(paths[0]):names[id],paths.ToArray(),false,id));
                }
                Query("SELECT id FROM threads WHERE is_pinned=1",r=>pins.Add(r.GetString(0)));
                Query("SELECT id,name FROM thread_sections",r=>{if(!r.IsDBNull(1))sections.Add(new(r.GetString(0),Json.SafeName(r.GetString(1))));});
            }
        }
        catch(Exception e) when(e is SqliteException or IOException or UnauthorizedAccessException){}
        return new(projects.ToArray(),assignments,unfiled,pins,positions,sections.ToArray());
    }
    internal static string FolderId(string path)=>"pc-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())))[..24].ToLowerInvariant();
    internal static Result Build(Layout view,Folder[] manual,JsonElement page,bool archived,Func<string,bool> own)
    {
        var folders=new Dictionary<string,Folder>(Paths);
        var groups=new List<Item>();
        foreach(var f in manual)folders[CodexEngine.Normalize(f.Path)]=f;
        Folder For(string path,string name)
        {
            if(!folders.TryGetValue(path,out var folder))
            {
                var display=Json.SafeName(name);
                folder=folders[path]=new(FolderId(path),display==""?"Thư mục trên PC":display,path,false);
            }
            return folder;
        }
        var paths=new List<(string Path,Group Group)>();
        var map=new Dictionary<string,Group>();
        foreach(var group in view.Groups)
        {
            foreach(var root in group.Roots){paths.Add((root,group));For(root,group.Name);}
            map[group.Id]=group;
            if(group.ServerId!="")map[group.ServerId]=group;
            groups.Add(new(group.Id,group.Name,For(group.Roots[0],group.Name).Id,group.Pinned));
        }
        paths.Sort((l,r)=>r.Path.Length.CompareTo(l.Path.Length));
        foreach(var folder in manual)
            if(!paths.Any(x=>Paths.Equals(x.Path,folder.Path)))groups.Add(new(folder.Id,folder.Name,folder.Id,false));
        var rows=new List<Row>();
        foreach(var t in page.Values("data"))
        {
            var id=t.Str("id",110);
            var path=CodexEngine.Normalize(t.Str("cwd",4096));
            if(!Guid.TryParseExact(id,"D",out _)||!CodexEngine.IsLocal(path)||t.Is("ephemeral")||t.Str("attachedToThreadId")!="")continue;
            Group? match=null;
            var free=view.Unfiled.Contains(id);
            if(!free)
            {
                if(!map.TryGetValue(t.Str("projectId"),out match)&&
                   !map.TryGetValue(view.Assignments.GetValueOrDefault(id,""),out match))
                    match=paths.FirstOrDefault(x=>Paths.Equals(path,x.Path)||path.StartsWith(x.Path+@"\",StringComparison.OrdinalIgnoreCase)).Group;
            }
            var folder=For(path,match?.Name??Path.GetFileName(path));
            var groupId=free?"other":match?.Id??folder.Id;
            if(groupId!="other"&&!groups.Any(g=>g.Id==groupId))groups.Add(new(groupId,folder.Name,folder.Id,false));
            var section=t.Get("section");
            rows.Add(new(id,CodexEngine.Title(t),t.Num("updatedAt")*1000,own(id),t.Str("model",100),folder.Id,
                groupId,section.Str("id",100),Json.SafeName(section.Str("name")),view.Pinned.Contains(id),
                view.Positions.GetValueOrDefault(id,int.MaxValue),archived,t.Str("reasoningEffort",40)));
        }
        return new(groups.ToArray(),view.Sections,rows.ToArray(),folders.Values.ToArray(),page.Str("nextCursor",3000));
    }
}
