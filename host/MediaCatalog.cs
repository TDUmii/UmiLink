using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace UmiLink;

// Only this descriptor crosses the wire with a chat row. It is not a file handle
// or authority to read a path. Opening always reconstructs the entry from Codex.
internal sealed record MediaRef(string Key,string Name,string Kind,string Mime,long Size,string Issue="");
internal sealed record MediaScope(string Root,string Thread,string Home);
internal sealed record MediaEntry(MediaRef View,string Path="",string Encoded="",long Modified=0);

internal static class MediaCatalog
{
    internal const long VideoLimit=200_000_000, ImageLimit=50_000_000;
    internal const int MaxItems=32;
    private const string Ext=@"(?:png|jpe?g|webp|gif|bmp|avif|mp4|m4v|mov|webm)";
    private static readonly Regex Links=new(
        @"(?:\]\(\s*<?(?<src>[^\r\n<>]{1,2048}?\."+Ext+@")(?:[?#][^)\r\n<>]{0,500})?>?(?:\s+""[^""\r\n]*"")?\s*\)|\x60(?<src>[^\x60\r\n]{1,2048}?\."+Ext+@")\x60)",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(150));
    private static readonly Regex InlineData=new(@"data:(?<mime>(?:image|video)/[a-zA-Z0-9+.-]+);base64,(?<data>[a-zA-Z0-9/+_=.-]*)",
        RegexOptions.IgnoreCase|RegexOptions.NonBacktracking|RegexOptions.CultureInvariant);
    private static readonly Regex SimpleId=new(@"\A[A-Za-z0-9_-]{1,150}\z",RegexOptions.CultureInvariant);
    private static readonly Regex Clipboard=new(@"\Acodex-clipboard-[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}\.png\z",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Dictionary<string,string> Types=new(StringComparer.OrdinalIgnoreCase){
        [".png"]="image/png",[".jpg"]="image/jpeg",[".jpeg"]="image/jpeg",[".gif"]="image/gif",
        [".webp"]="image/webp",[".bmp"]="image/bmp",[".avif"]="image/avif",
        [".mp4"]="video/mp4",[".m4v"]="video/mp4",[".webm"]="video/webm",[".mov"]="video/quicktime"
    };
    private static readonly HashSet<string> Reserved=new(StringComparer.OrdinalIgnoreCase){
        ".git",".svn",".ssh",".aws",".gnupg",".azure",".kube",".env",".codex","node_modules","$Recycle.Bin","System Volume Information"
    };
    private static string Field(JsonElement e,string key)=>e.Get(key).ValueKind==JsonValueKind.String?e.Get(key).GetString()!:"";
    private static string Key(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32];
    internal static string CleanText(string text)=>text.Contains("data:",StringComparison.OrdinalIgnoreCase)?
        InlineData.Replace(text,"[tệp đa phương tiện]"):text;
    internal static string Issue(string mime,long size)=>size<=0?"empty":
        mime.StartsWith("video/",StringComparison.Ordinal)?size>=VideoLimit?"large":"":size>ImageLimit?"large":"";
    private static MediaRef Describe(string key,string name,string mime,long size,string? issue=null)
    {
        name=Json.Limit(Regex.Replace(name,@"[\p{Cc}\p{Cf}<>]",""),160);
        return new(key,name,mime.StartsWith("video/")?"video":"image",mime,size,issue??Issue(mime,size));
    }

    internal static MediaEntry[] Find(JsonElement item,MediaScope scope)
    {
        var id=item.Str("id",200);
        if(id==""||item.Get("moderation").Get("display").Str("mode")=="hide")return [];
        var results=new List<MediaEntry>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(MediaEntry? entry)
        {
            // A path mentioned in prose is not a shared attachment. Don't even
            // advertise an out-of-scope basename or let it occupy a card slot.
            if(entry!=null&&entry.View.Issue!="scope"&&results.Count<MaxItems&&seen.Add(entry.View.Key))results.Add(entry);
        }
        void Data(string encoded,string mime="")
        {
            if(results.Count>=MaxItems||encoded.Length==0)return;
            if(encoded.StartsWith("data:",StringComparison.OrdinalIgnoreCase)){
                var sep=encoded.IndexOf(";base64,",StringComparison.OrdinalIgnoreCase);
                if(sep<6||sep>40)return;
                mime=encoded[5..sep].ToLowerInvariant();
                encoded=encoded[(sep+8)..];
            }
            var suffix=Types.FirstOrDefault(t=>t.Value==mime).Key;
            if(suffix==null||!mime.StartsWith("image/",StringComparison.Ordinal)||encoded.Length<4)return;
            long size=(long)encoded.Length/4*3-(encoded.EndsWith("==")?2:encoded.EndsWith('=')?1:0);
            var tag=Key(id+"|inline|"+results.Count+"|"+mime+"|"+encoded.Length+"|"+encoded[..Math.Min(encoded.Length,100)]+"|"+encoded[^Math.Min(encoded.Length,100)..]);
            Add(new(Describe(tag,"Ảnh "+(results.Count+1)+suffix,mime,size),Encoded:encoded));
        }
        void Text(string text)
        {
            try{
                if(text.Contains("data:",StringComparison.OrdinalIgnoreCase))
                    foreach(Match m in InlineData.Matches(text)){
                        if(results.Count>=MaxItems)break;
                        Data(m.Groups["data"].Value,m.Groups["mime"].Value.ToLowerInvariant());
                    }
                foreach(Match m in Links.Matches(CleanText(Json.Limit(text,104000)))){
                    if(results.Count>=MaxItems)break;
                    Add(Local(scope,m.Groups["src"].Value,false,true));
                }
            }catch(RegexMatchTimeoutException){}
        }
        switch(item.Str("type")){
            case "agentMessage":Text(Field(item,"text"));break;
            case "userMessage":
                foreach(var c in item.Values("content")){
                    if(results.Count>=MaxItems)break;
                    switch(c.Str("type")){
                        case "localImage":Add(Local(scope,c.Str("path",4096),true,false));break;
                        case "image":Data(Field(c,"url"));break;
                        case "text":Text(CodexEngine.UserText(Field(c,"text")));break;
                    }
                }
                break;
            case "imageView":Add(Local(scope,item.Str("path",4096),false,false));break;
            case "imageGeneration":
                if(item.Str("status") is "inProgress" or "failed" or "cancelled")break;
                var saved=item.Str("savedPath",4096);
                if(saved==""&&SimpleId.IsMatch(id)&&SimpleId.IsMatch(scope.Thread))
                    saved=Path.Combine(scope.Home,"generated_images",scope.Thread,id+".png");
                var entry=Local(scope,saved,false,false);
                if(entry?.View.Issue==""||entry?.View.Issue=="large")Add(entry);
                else {
                    Data(Field(item,"result"),"image/png");
                    if(results.Count==0)Add(entry);
                }
                break;
            case "functionCallOutput":
                foreach(var c in item.Values("output").Where(c=>c.Str("type")=="input_image").Take(MaxItems))Data(Field(c,"image_url"));
                break;
            case "dynamicToolCall":
                foreach(var c in item.Values("contentItems").Where(c=>c.Str("type")=="inputImage").Take(MaxItems))Data(Field(c,"imageUrl"));
                break;
            case "mcpToolCall":
                foreach(var c in item.Get("result").Values("content").Where(c=>c.Str("type")=="image").Take(MaxItems))Data(Field(c,"data"),c.Str("mimeType",40));
                break;
        }
        return results.ToArray();
    }

    private static bool Inside(string path,string root)=>path.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))+"\\",StringComparison.OrdinalIgnoreCase);
    private static bool Visualization(string path,MediaScope scope)
    {
        var root=Path.Combine(scope.Home,"visualizations");
        if(!Inside(path,root))return false;
        var parts=Path.GetRelativePath(root,path).Split('\\');
        return parts.Length>=5&&parts[3].Equals(scope.Thread,StringComparison.OrdinalIgnoreCase)&&
            DateOnly.TryParseExact(string.Join('-',parts.Take(3)),"yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out _);
    }
    private static bool PlainLocal(string path)
    {
        if(!CodexEngine.IsLocal(path)||path.AsSpan(2).Contains(':')||path.Length>4096)return false;
        string drive=Path.GetPathRoot(path)!;
        if(new DriveInfo(drive).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram))return false;
        // Check from the root down. Never follow junctions, symlinks or cloud
        // placeholders, even just to read a file length for the transcript.
        string current=drive;
        foreach(var segment in path[drive.Length..].Split('\\')){
            if(segment==""||segment.EndsWith('.')||segment.EndsWith(' '))return false;
            current=Path.Combine(current,segment);
            var attr=File.GetAttributes(current);
            if((attr&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.System|FileAttributes.Device))!=0)return false;
        }
        return true;
    }
    internal static MediaEntry? Local(MediaScope scope,string value,bool fromClipboard=false,bool markdown=true)
    {
        if(value.Length is <1 or >4096)return null;
        try{
            string raw=value.Trim();
            if(markdown){
                if(raw.StartsWith("file:///",StringComparison.OrdinalIgnoreCase))raw=raw[8..];
                if(raw.StartsWith("sandbox:/",StringComparison.OrdinalIgnoreCase))raw=raw[9..];
                raw=Uri.UnescapeDataString(raw);
                if(raw.Length>=4&&raw[0]=='/'&&raw[2]==':')raw=raw[1..];
            }
            raw=raw.Replace('/','\\');
            if(raw.StartsWith('\\')||raw.Any(char.IsControl)||raw.ContainsAnyInvalidMediaChar()||
                raw.Split('\\').Any(p=>p==".."||p!= "."&&(p.EndsWith('.')||p.EndsWith(' '))))return null;
            if(Path.IsPathRooted(raw)&&!CodexEngine.IsLocal(raw)||raw.AsSpan(Math.Min(raw.Length,2)).Contains(':'))return null;
            if(!Types.TryGetValue(Path.GetExtension(raw),out string? mime))return null;
            var path=Path.GetFullPath(raw,scope.Root);
            var name=Path.GetFileName(path);
            if(name.Length==0||name.StartsWith('.'))return null;
            MediaEntry Unavailable(string issue)=>new(Describe(Key(path),name,mime,0,issue));
            bool owned=SimpleId.IsMatch(scope.Thread)&&
                (Inside(path,Path.Combine(scope.Home,"generated_images",scope.Thread))||Inside(path,Path.Combine(scope.Home,"attachments",scope.Thread))||Visualization(path,scope));
            bool pasted=fromClipboard&&Clipboard.IsMatch(name)&&
                string.Equals(Path.TrimEndingDirectorySeparator(Path.GetTempPath()),Path.GetDirectoryName(path),StringComparison.OrdinalIgnoreCase);
            if(!owned&&!pasted&&(!Inside(path,scope.Root)||Inside(path,scope.Home)||
                Path.GetRelativePath(scope.Root,path).Split('\\').Any(Reserved.Contains)))return Unavailable("scope");
            try{
                if(!PlainLocal(path))return Unavailable("scope");
                var fi=new FileInfo(path);
                if(!fi.Exists)return Unavailable("missing");
                long size=fi.Length,modified=fi.LastWriteTimeUtc.Ticks;
                var view=Describe(Key(path.ToUpperInvariant()+"|"+size+"|"+modified),name,mime,size);
                return new(view,path,Modified:modified);
            }catch(FileNotFoundException){return Unavailable("missing");}
            catch(DirectoryNotFoundException){return Unavailable("missing");}
            catch(Exception){return Unavailable("scope");}
        }catch(Exception){return null;}
    }
    private static bool ContainsAnyInvalidMediaChar(this string s)=>s.IndexOfAny(['*','?','"','<','>','|'])>=0;

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    private static extern uint GetFinalPathNameByHandle(SafeFileHandle file,StringBuilder buffer,uint length,uint flags);

    internal static Stream Open(MediaEntry entry)
    {
        var meta=entry.View;
        if(meta.Issue!=""||Issue(meta.Mime,meta.Size)!="")throw new InvalidDataException();
        Stream? stream=null;
        try{
            if(entry.Path!=""){
                if(!PlainLocal(entry.Path))throw new InvalidDataException();
                var file=new FileStream(entry.Path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
                stream=file;
                var actual=new StringBuilder(32768);
                uint n=GetFinalPathNameByHandle(file.SafeFileHandle,actual,(uint)actual.Capacity,0);
                if(n==0||n>=actual.Capacity||!string.Equals(CodexEngine.Normalize(actual.ToString()),entry.Path,StringComparison.OrdinalIgnoreCase)
                    ||File.GetLastWriteTimeUtc(file.SafeFileHandle).Ticks!=entry.Modified)throw new InvalidDataException();
            }else stream=new MemoryStream(Convert.FromBase64String(entry.Encoded),false);
            if(stream.Length!=meta.Size)throw new InvalidDataException();
            Span<byte> header=stackalloc byte[32];
            stream.ReadExactly(header[..(int)Math.Min(header.Length,meta.Size)]);
            if(meta.Size<12||!Matches(meta.Mime,header[..(int)Math.Min(header.Length,meta.Size)]))throw new InvalidDataException();
            stream.Position=0;
            return stream;
        }catch{stream?.Dispose();throw;}
    }
    private static bool Matches(string mime,ReadOnlySpan<byte> b)=>mime switch{
        "image/png"=>b.StartsWith(new byte[]{137,80,78,71,13,10,26,10}),
        "image/jpeg"=>b[0]==255&&b[1]==216&&b[2]==255,
        "image/webp"=>b.StartsWith("RIFF"u8)&&b[8..].StartsWith("WEBP"u8),
        "image/gif"=>b.StartsWith("GIF87a"u8)||b.StartsWith("GIF89a"u8),
        "image/bmp"=>b.StartsWith("BM"u8),
        "image/avif"=>b[4..].StartsWith("ftypavif"u8)||b[4..].StartsWith("ftypavis"u8),
        "video/mp4" or "video/quicktime"=>b[4..].StartsWith("ftyp"u8)&&!b[8..].StartsWith("avi"u8)&&!b[8..].StartsWith("hei"u8),
        "video/webm"=>b.StartsWith(new byte[]{0x1a,0x45,0xdf,0xa3}),
        _=>false
    };
}
