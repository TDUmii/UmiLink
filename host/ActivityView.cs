using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;

namespace UmiLink;

// Only public, rendered tool events are eligible. Arguments to MCP tools, raw model
// items and other event types never become command details.
internal static class ActivityView
{
    internal record Detail(string Command,string Output,bool Cut,string State,long? DurationMs,int? ExitCode,string Folder);
    const RegexOptions Safe=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking;
    private static readonly Regex Token=new(@"(?:bearer\s+[^\s""']+|(?:sk[-_]|agt_|gh[pousr]_|github_pat_)[a-z0-9_-]{10,}|eyJ[\w-]+\.[\w-]+\.[\w-]+)",Safe);
    private static readonly Regex Field=new(@"((?:password|passwd|pwd|access[._-]?token|refresh[._-]?token|api[._-]?key|authorization|client[._-]?secret|secret|token)[""']?\s*(?:[:=]\s*|\s+))(?:""[^""\r\n]*""|'[^'\r\n]*'|[^\s,;]+)",Safe);
    private static readonly Regex Key=new(@"-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----[\s\S]*?(?:-----END [A-Z0-9 ]*PRIVATE KEY-----|\z)",Safe);
    private static readonly Regex Control=new(@"\x1b\[[0-9;?]*[ -/]*[@-~]|[\x00-\x08\x0B\x0C\x0E-\x1F\x7F]",Safe);
    private static readonly Regex Wrapper=new(@"^\s*[""']?(?:[^""'\r\n]*[\\/])?(?:(?:powershell|pwsh)(?:\.exe)?[""']?\s+(?:(?:-NoProfile|-NoLogo|-NonInteractive)\s+)*-(?:Command|c)|(?:bash|sh|zsh)\s+-[lc]+|cmd(?:\.exe)?[""']?\s+/c)\s+",Safe);
    internal static string Clean(string text)
    {
        if(string.IsNullOrEmpty(text))return "";
        text=Control.Replace(text,"");
        if(text.Contains("PRIVATE KEY",StringComparison.OrdinalIgnoreCase))text=Key.Replace(text,"[đã ẩn khóa]");
        return Field.Replace(Token.Replace(text,"[đã ẩn]"),"$1[đã ẩn]");
    }
    private static long? Duration(JsonElement item)=>item.Get("durationMs").TryNumber(out long n)&&n>=0?n:null;
    private static int? Exit(JsonElement item)=>item.Get("exitCode").ValueKind==JsonValueKind.Number&&item.Get("exitCode").TryGetInt32(out var n)?n:null;
    private static bool TryNumber(this JsonElement element,out long value)
    {
        value=0;
        return element.ValueKind==JsonValueKind.Number&&element.TryGetInt64(out value);
    }
    private static string Short(string value,int n)=>value.Length<=n?value:Json.Limit(value,n-1)+"…";
    private static string Label(JsonElement item,string preview)
    {
        var action=item.Values("commandActions").FirstOrDefault();
        string name=action.Str("name",100);
        var label=action.Str("type") switch
        {
            "read" when name!=""=>"Đọc "+name,
            "listFiles"=>"Liệt kê tệp "+action.Str("path",116),
            "search" when action.Str("query")!=""=>"Tìm "+action.Str("query",116),
            _=>preview==""?"Chạy lệnh":preview
        };
        return Short(Clean(label).Trim(),125);
    }
    internal static CodexEngine.PartView Summary(JsonElement item,long time)
    {
        var preview=Clean(item.Str("command",1250));
        preview=Wrapper.Replace(preview,"").Trim().Trim('"','\'').Trim();
        var first=preview.Split(['\n','\r'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).FirstOrDefault()??"";
        if(first.StartsWith("rtk ",StringComparison.OrdinalIgnoreCase))first=first[4..];
        return new(item.Str("id",200),"tool",Short(first,180),time,State:item.Str("status",30),Label:Label(item,first),
            Kind:"command",DurationMs:Duration(item),ExitCode:Exit(item));
    }
    internal static Detail Describe(JsonElement item)
    {
        if(item.Str("type")!="commandExecution")throw new InvalidOperationException("Hoạt động này không có lệnh Codex để xem.");
        var command=Clean(item.Str("command",65536));
        var raw=item.Get("aggregatedOutput");
        var output=raw.ValueKind==JsonValueKind.String?raw.GetString()??"":"";
        bool cut=command.Length>24000||output.Length>48000;
        // Avoid keeping large process logs on the phone. Redact before taking the tail.
        output=Clean(output);
        if(output.Length>48000)
        {
            int tail=output.Length-30000;
            if(char.IsLowSurrogate(output[tail]))tail++;
            output=Json.Limit(output,18000)+"\n\n… Đã thu gọn phần giữa …\n\n"+output[tail..];
        }
        return new(Short(command,24000),output.TrimEnd(),cut,item.Str("status",30),Duration(item),Exit(item),
            Clean(item.Str("cwd",380)));
    }
    internal static string? SessionFile(string home,string id,string file)
    {
        // Never take a path from the phone. Only recognize Codex's own local session files.
        if(!Guid.TryParseExact(id,"D",out _)||string.IsNullOrEmpty(file))return null;
        try
        {
            var path=CodexEngine.Normalize(file);
            if(!CodexEngine.IsLocal(path))return null;
            path=Path.GetFullPath(path);
            if(!Path.GetFileName(path).EndsWith(id+".jsonl",StringComparison.OrdinalIgnoreCase))return null;
            foreach(var root in new[]{"sessions","archived_sessions"})
                if(path.StartsWith(Path.GetFullPath(Path.Combine(home,root))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return path;
        }
        catch(Exception e)when(e is IOException or ArgumentException or NotSupportedException){}
        return null;
    }
    internal static string Stamp(string? file)
    {
        if(file==null)return "";
        try
        {
            var info=new FileInfo(file);
            if(info.Exists&&info.LinkTarget==null)
                return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{info.Name}|{info.Length}|{info.LastWriteTimeUtc.Ticks}")))[..24];
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        return "";
    }
}
