using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace UmiLink;

// The phone supplies a filter and a project ID, never a search root or a
// skill path. Only selected, currently enabled entries can become native inputs.
internal sealed class ComposerCatalog
{
    internal sealed record Entry(string Kind,string Name,string Label,string Token,string Detail,string Path)
    {
        public string Key {get;}=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            Kind+"\n"+Name+"\n"+(Kind is "file" or "folder"?Detail:Path))))[..32];
        internal object Display()=>new{Key,Kind,Label,Token,Detail};
    }
    private sealed record Page(long At,Task<Entry[]> Result);
    private readonly Dictionary<(string,string),Page> pages=new();
    private readonly object gate=new();
    private static readonly HashSet<string> Omit=new(StringComparer.OrdinalIgnoreCase){
        "node_modules","obj","bin","target","__pycache__","venv","System Volume Information","$RECYCLE.BIN",
        "id_rsa","id_ed25519","id_dsa","id_ecdsa","auth.json","credentials.json","secrets.json","local.properties",
        "desktop.ini","thumbs.db","keystore.properties","key.properties","service-account.json"
    };
    private static readonly HashSet<string> HiddenExtensions=new(StringComparer.OrdinalIgnoreCase){
        ".p12",".pfx",".key",".pem",".jks",".keystore",".kdbx",".dpapi",".lnk",".url"
    };
    private static bool SafeName(string name)=>!string.IsNullOrWhiteSpace(name)&&name.Length<=240&&
        !name.StartsWith('.')&&!Omit.Contains(name)&&!HiddenExtensions.Contains(Path.GetExtension(name))&&
        !name.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c)==UnicodeCategory.Format);
    private static bool LocalDirectory(DirectoryInfo target)
    {
        for(var dir=target;dir!=null;dir=dir.Parent)
            if(!dir.Exists||(dir.Attributes&FileAttributes.ReparsePoint)!=0)return false;
        return true;
    }
    internal static Entry[] Files(Folder folder,CancellationToken stop)
    {
        string path=CodexEngine.Normalize(folder.Path);
        if(!CodexEngine.IsLocal(path))return [];
        var root=new DirectoryInfo(path);
        if(root.Parent==null||!LocalDirectory(root))return [];
        var timer=Stopwatch.StartNew();
        var options=new EnumerationOptions{IgnoreInaccessible=true,RecurseSubdirectories=false,
            AttributesToSkip=FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline};
        var queue=new Queue<DirectoryInfo>();queue.Enqueue(root);
        var rows=new List<Entry>();int visited=0;
        while(queue.TryDequeue(out var dir)){
            stop.ThrowIfCancellationRequested();
            if(timer.ElapsedMilliseconds>1800)break;
            try{
                if(!LocalDirectory(dir))continue;
                foreach(var item in dir.EnumerateFileSystemInfos("*",options)){
                    if(++visited>32000||rows.Count>=16000||timer.ElapsedMilliseconds>1800)return rows.ToArray();
                    if(!SafeName(item.Name)||(item.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                    var rel=Path.GetRelativePath(root.FullName,item.FullName).Replace('\\','/');
                    if(rel.Length>420||rel.StartsWith("../",StringComparison.Ordinal)||Path.IsPathRooted(rel))continue;
                    bool directory=item is DirectoryInfo;
                    if(directory){rel+="/";queue.Enqueue((DirectoryInfo)item);}
                    var token=rel.Any(char.IsWhiteSpace)?"@\""+rel+"\"":"@"+rel;
                    rows.Add(new(directory?"folder":"file",item.Name,item.Name,token,rel,""));
                }
            }catch(Exception ex)when(ex is UnauthorizedAccessException or IOException){/* Skip inaccessible local entries. */}
        }
        return rows.ToArray();
    }
    private static string Slug(string s)=>Regex.Replace(Fold(s),@"[^\p{L}\p{N}_.:-]+","-").Trim('-');
    private static string Fold(string value)=>string.Concat(value.ToLowerInvariant().Normalize(NormalizationForm.FormD)
        .Where(c=>char.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)).Replace('đ','d');
    internal static Entry[] Skills(JsonElement response,Folder folder)
    {
        var list=new List<Entry>();
        foreach(var root in response.Values("data")){
            if(!string.Equals(CodexEngine.Normalize(root.Str("cwd",4096)),CodexEngine.Normalize(folder.Path),StringComparison.OrdinalIgnoreCase))continue;
            foreach(var skill in root.Values("skills").Take(1000)){
                string name=skill.Str("name",121),path=skill.Str("path",4097);
                if(!skill.Is("enabled")||name.Length is 0 or >120||!Regex.IsMatch(name,@"\A[\p{L}\p{N}_.:-]+\z")||
                    path.Length is 0 or >4096||path.Any(char.IsControl)||!path.EndsWith("SKILL.md",StringComparison.OrdinalIgnoreCase))continue;
                string title=Json.SafeName(skill.Get("interface").Str("displayName",100));
                list.Add(new("skill",name,title==""?name:title,"$"+name,
                    title!=""&&title!=name?name:"Kỹ năng Codex",path));
            }
        }
        return list.DistinctBy(x=>x.Key).ToArray();
    }
    internal static Entry[] Apps(JsonElement runtime,IEnumerable<JsonElement> listings)
    {
        var names=listings.SelectMany(x=>x.Values("data")).Where(x=>x.Is("isAccessible")&&x.Is("isEnabled"))
            .DistinctBy(x=>x.Str("id")).ToDictionary(x=>x.Str("id"),x=>Json.SafeName(x.Str("name")));
        var entries=new List<Entry>();
        foreach(var row in runtime.Values("apps").Take(512)){
            var id=row.Str("id",257);
            if(!row.Is("enabled")||!row.Is("callable")||id.Length is 0 or >256||!Regex.IsMatch(id,@"\A[A-Za-z0-9_.:@-]+\z"))continue;
            string runtimeName=Json.SafeName(row.Str("runtimeName"));
            if(!names.TryGetValue(id,out var name)||name=="")name=runtimeName;
            string slug=Slug(name);
            if(slug.Length>0)entries.Add(new("app",name,name,"$"+slug,"Ứng dụng Codex","app://"+id));
        }
        return entries.DistinctBy(x=>x.Key).ToArray();
    }
    internal static Entry[] Plugins(JsonElement result)
    {
        var rows=new List<Entry>();
        foreach(var plugin in result.Values("marketplaces").SelectMany(x=>x.Values("plugins")).Take(1000)){
            if(!plugin.Is("installed")||!plugin.Is("enabled")||plugin.Str("availability")!="AVAILABLE"||
                plugin.Str("disabledReason")!=""||plugin.Is("mustShowInstallationInterstitial"))continue;
            string id=plugin.Str("id",257),name=Json.SafeName(plugin.Str("name"));
            if(id.Length is 0 or >256||!Regex.IsMatch(id,@"\A[A-Za-z0-9_.:@-]+\z")||Slug(name)=="")continue;
            string label=Json.SafeName(plugin.Get("interface").Str("displayName",90));
            rows.Add(new("plugin",name,label==""?name:label,"@"+Slug(name),"Tiện ích Codex","plugin://"+id));
        }
        return rows.DistinctBy(x=>x.Key).ToArray();
    }
    internal static Entry[] Filter(IEnumerable<Entry> rows,string query)
    {
        var q=Fold(query.Trim().TrimStart('"').Replace('\\','/'));
        int Score(Entry row){
            if(q=="")return row.Kind=="folder"?0:1;
            string name=Fold(row.Name),label=Fold(row.Label);
            if(name==q||label==q)return 0;
            if(name.StartsWith(q,StringComparison.Ordinal)||label.StartsWith(q,StringComparison.Ordinal))return 1;
            if(name.Contains(q)||label.Contains(q))return 2;
            return Fold(row.Detail).Contains(q)?3:4;
        }
        return rows.Select(row=>(row,rank:Score(row))).Where(p=>p.rank<4)
            .OrderBy(p=>p.rank).ThenBy(p=>p.row.Detail.Count(c=>c=='/')).ThenBy(p=>p.row.Label,StringComparer.OrdinalIgnoreCase)
            .Take(40).Select(p=>p.row).ToArray();
    }
    internal void Clear(){lock(gate)pages.Clear();}
    internal Task<Entry[]> Read(string source,Folder folder,CodexRpc rpc,CancellationToken stop,bool refresh=false)
    {
        if(source is not ("files" or "skills" or "apps"))throw new InvalidOperationException("Nhóm gợi ý không hợp lệ.");
        var key=(folder.Path,source);
        lock(gate){
            long now=Environment.TickCount64;
            if(pages.TryGetValue(key,out var page)&&(!page.Result.IsCompleted||
                !refresh&&page.Result.IsCompletedSuccessfully&&now-page.At<(source=="files"?12000:45000)))return page.Result;
            if(pages.Count>=9)pages.Remove(pages.MinBy(k=>k.Value.At).Key);
            var task=Get();pages[key]=new(now,task);return task;
        }
        async Task<Entry[]> Get(){
            if(source=="files")return await Task.Run(()=>Files(folder,stop),stop);
            if(source=="skills")return Skills(await rpc.Request("skills/list",new{cwds=new[]{folder.Path},forceReload=refresh},10),folder);
            JsonElement effective=default,plugins=default;
            try{plugins=await rpc.Request("plugin/installed",new{cwds=new[]{folder.Path}},8);}
            catch(Exception e)when(e is InvalidOperationException or TimeoutException){}
            try{effective=await rpc.Request("app/installed",new{forceRefresh=false},8);}
            catch(Exception e)when(plugins.ValueKind==JsonValueKind.Object&&e is InvalidOperationException or TimeoutException){}
            var extensions=Plugins(plugins);
            if(!effective.Values("apps").Any(x=>x.Is("callable")&&x.Is("enabled")))return extensions;
            // app/installed determines availability. The catalog supplies only
            // display names, so a failed lookup can use the runtime's own name.
            var listings=new List<JsonElement>();
            try{
                string? cursor=null;
                for(int i=0;i<4;i++){
                    var response=await rpc.Request("app/list",new{cursor,limit=100,forceRefetch=false},6);
                    listings.Add(response);cursor=response.Str("nextCursor",3000);if(cursor=="")break;
                }
            }catch(Exception e)when(e is TimeoutException or InvalidOperationException or IOException){}
            return Apps(effective,listings).Concat(extensions).ToArray();
        }
    }
    internal static object[] Attach(object[] input,string text,JsonElement refs,IEnumerable<Entry> permitted)
    {
        var rows=new List<object>(input);
        var ids=new HashSet<string>();
        if(refs.ValueKind!=JsonValueKind.Array||refs.GetArrayLength() is 0 or >8)throw InvalidReference();
        foreach(var requested in refs.EnumerateArray()){
            string key=requested.Str("key",33),kind=requested.Str("kind",12);
            if(kind is not ("app" or "skill" or "plugin")||key.Length!=32||!ids.Add(key))throw InvalidReference();
            var item=permitted.FirstOrDefault(m=>m.Kind==kind&&m.Key==key);
            if(item==null||!Regex.IsMatch(text,@"(?<![\p{L}\p{N}_$])"+Regex.Escape(item.Token)+@"(?![\p{L}\p{N}_:-])"))throw InvalidReference();
            rows.Add(new{type=kind=="skill"?"skill":"mention",name=item.Name,path=item.Path});
        }
        return rows.ToArray();
    }
    internal static InvalidOperationException InvalidReference()=>new("Kỹ năng hoặc ứng dụng đã thay đổi. Hãy chọn lại bằng @ trước khi gửi.");
}

internal sealed partial class CodexEngine
{
    private readonly ComposerCatalog composer=new();
    private async Task ComposerHints(JsonElement p,Folder folder,string rid,string actor,bool remote,Func<bool> allowed,Action<object> send)
    {
        var source=p.Str("source",12);
        if(!Authorized(actor,remote)||!Guid.TryParseExact(rid,"D",out _)||storage.Current.Paused)throw PermissionRequired();
        int before=Volatile.Read(ref revision);
        ComposerCatalog.Entry[] items;
        try{
            var all=await composer.Read(source,folder,rpc,stopQuestions.Token,p.Is("refresh"));
            items=ComposerCatalog.Filter(all,p.Str("query",180));
        }catch(Exception ex)when(ex is IOException or TimeoutException or InvalidOperationException or UnauthorizedAccessException){
            throw new InvalidOperationException("Chưa lấy được gợi ý từ Codex trên PC. Hãy thử lại.");
        }
        if(allowed()&&before==Volatile.Read(ref revision)&&Authorized(actor,remote)&&!storage.Current.Paused&&Projects().Contains(folder))
            send(new{kind="composerHints",source,rid,project=folder.Id,items=items.Select(x=>x.Display()).ToArray()});
    }
    private async Task<object[]> AddMentions(JsonElement p,string text,object[] input,Folder folder,Func<bool> allowed)
    {
        var refs=p.Get("references");
        if(refs.ValueKind==JsonValueKind.Undefined)return input;
        if(!allowed()||storage.Current.Paused)throw PermissionRequired();
        if(refs.ValueKind!=JsonValueKind.Array||refs.GetArrayLength() is <1 or >8)throw ComposerCatalog.InvalidReference();
        var kinds=refs.EnumerateArray().Select(x=>x.Str("kind",12)).Distinct().ToArray();
        if(kinds.Any(k=>k is not ("skill" or "app" or "plugin")))throw ComposerCatalog.InvalidReference();
        ComposerCatalog.Entry[][] sources;
        try{
            sources=await Task.WhenAll(kinds.Select(k=>k=="skill"?"skills":"apps").Distinct()
                .Select(source=>composer.Read(source,folder,rpc,stopQuestions.Token,true)));
        }catch(Exception ex)when(ex is InvalidOperationException or IOException or TimeoutException){throw ComposerCatalog.InvalidReference();}
        if(!allowed()||storage.Current.Paused)throw PermissionRequired();
        return ComposerCatalog.Attach(input,text,refs,sources.SelectMany(x=>x));
    }
}
