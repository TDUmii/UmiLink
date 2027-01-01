using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Management.Deployment;

namespace UmiLink;

// Resolve a registered Windows package even when ChatGPT isn't running and no
// shell alias exists. The app GUI itself must never receive app-server flags.
internal static class CodexInstall
{
    private static readonly string[] Families=["OpenAI.Codex_2p2nqsd0c76g0","OpenAI.ChatGPT-Desktop_2p2nqsd0c76g0"];
    internal static IReadOnlyList<string> DesktopFamilies=>Families;
    private static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
    private static readonly object cacheGate=new();
    private static string[] packaged=[];
    private static long checkedAt;
    internal static string? Embedded(string root,string family,string fullName)
    {
        int split=family.LastIndexOf('_');
        if(split<1||!Families.Contains(family,Paths)||!Path.IsPathFullyQualified(root)||root.StartsWith(@"\\",StringComparison.Ordinal)||
            !Paths.Equals(Path.GetFileName(Path.TrimEndingDirectorySeparator(root)),fullName)||
            !fullName.StartsWith(family[..split]+"_",StringComparison.OrdinalIgnoreCase)||
            !fullName.EndsWith("_"+family[split..],StringComparison.OrdinalIgnoreCase))return null;
        return Path.Combine(root,"app","resources","codex.exe");
    }
    private static string[] Packages()
    {
        lock(cacheGate){
            if(Json.Now-checkedAt is >=0 and <30000&&packaged.Length>0&&packaged.All(File.Exists))return packaged;
            var paths=new List<string>();
            foreach(var family in Families){
                try{
                    var manager=new PackageManager();
                    foreach(var app in manager.FindPackagesForUser("",family)){
                        try{
                            if(app.IsFramework||app.IsResourcePackage||app.IsDevelopmentMode||!Paths.Equals(app.Id.FamilyName,family))continue;
                            var exe=Embedded(app.InstalledLocation.Path,app.Id.FamilyName,app.Id.FullName);
                            if(exe!=null&&File.Exists(exe))paths.Add(exe);
                        }catch(Exception){}
                    }
                }catch(Exception){}
            }
            // Some systems restrict PackageManager queries. Use only the
            // recognized signed Store location for an already running GUI.
            if(paths.Count==0)foreach(var proc in Process.GetProcessesByName("ChatGPT").Concat(Process.GetProcessesByName("Codex"))){
                try{
                    if(proc.MainModule?.FileName is not string gui||!CodexWindow.IsCodexDesktopPath(gui))continue;
                    var path=Path.Combine(Path.GetDirectoryName(gui)!,"resources","codex.exe");
                    if(File.Exists(path))paths.Add(path);
                }catch(Exception){}finally{proc.Dispose();}
            }
            packaged=paths.Distinct(Paths).ToArray();checkedAt=Json.Now;
            return packaged;
        }
    }
    internal readonly record struct Candidate(string Path,bool Desktop);
    public static IEnumerable<Candidate> Locate()
    {
        var seen=new HashSet<string>(Paths);
        foreach(var path in Packages())if(seen.Add(path))yield return new(path,true);
        foreach(var path in Standalone())if(seen.Add(path)&&File.Exists(path))yield return new(path,false);
    }
    private static IEnumerable<string> Standalone()
    {
        var home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var npm=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"npm","node_modules","@openai");
        string[] archs=RuntimeInformation.OSArchitecture==Architecture.Arm64?["arm64","x64"]:["x64"];
        foreach(var parent in new[]{Path.Combine(npm,"codex","node_modules","@openai"),npm})
            foreach(var arch in archs){
                var vendor=Path.Combine(parent,"codex-win32-"+arch,"vendor",arch=="x64"?"x86_64-pc-windows-msvc":"aarch64-pc-windows-msvc");
                yield return Path.Combine(vendor,"bin","codex.exe");
                yield return Path.Combine(vendor,"codex","codex.exe");
            }
        yield return Path.Combine(home,".codex","bin","codex.exe");
        yield return Path.Combine(home,".local","bin","codex.exe");
        foreach(var entry in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
            var dir=entry.Trim().Trim('"');
            if(Path.IsPathFullyQualified(dir)&&!dir.StartsWith(@"\\",StringComparison.Ordinal)&&!dir.Contains("WindowsApps",StringComparison.OrdinalIgnoreCase))
                yield return Path.Combine(dir,"codex.exe");
        }
    }
}
