using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace UmiLink;

internal static class UpdateInstaller
{
    private static string Root=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".umilink","updates");
    private static string Signal(string id,string action)=>@"Local\UmiLink.Update.v1."+id+"."+action;
    private static readonly StringComparer Paths=StringComparer.OrdinalIgnoreCase;
    private static readonly Regex Allowed=new(@"\A(?:UmiLink\.(?:exe|apk|ico)|(?:README|CHANGELOG|THIRD-PARTY|SECURITY)\.md|android/NOTICES\.txt|docs/(?:HUONG-DAN|KIEM-THU)\.md|docs/preview/(?:windows|android)(?:-[a-z0-9-]+)?\.png|Notices/(?:Apache-2\.0|dependencies|interface)\.txt|Notices/(?:WebView2|dotnet/[A-Za-z0-9][A-Za-z0-9.-]*[A-Za-z0-9])/(?:LICENSE|NOTICE|THIRD-PARTY-NOTICES)(?:\.txt|\.md)?)\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    private static void CheckNormal(string path)
    {
        // Walk components one at a time, including junctions and dangling links.
        for(string? item=Path.GetFullPath(path);item!=null;item=Path.GetDirectoryName(item)){
            try{if(File.GetAttributes(item).HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException();}
            catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        }
    }
    // In-app updates intentionally keep Inno Setup's uninstall log and
    // shortcuts. Refresh only our matching per-user Apps & Features entry.
    internal static void RefreshRegistration()
    {
        try{
            const string uninstall=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\UmiLink.Desktop_is1";
            using var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(uninstall,true);
            if(key?.GetValue("InstallLocation") is not string location||Environment.ProcessPath is not string file||
               !Path.IsPathFullyQualified(location)||!Paths.Equals(Path.GetFullPath(Path.Combine(location,"UmiLink.exe")),file))return;
            var version=ReleaseManifest.Current;
            if(key.GetValue("DisplayVersion") as string!=version)key.SetValue("DisplayVersion",version);
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException){}
    }
    public static string CreateStaging(string home)
    {
        string parent=Path.GetFullPath(Path.Combine(home,"updates"));
        if(!Paths.Equals(parent,Root))throw new InvalidDataException();
        string path=Path.Combine(parent,Guid.NewGuid().ToString("N"));
        CheckNormal(path);Directory.CreateDirectory(path);return path;
    }
    private static bool IsStage(string dir)=>Paths.Equals(Path.GetDirectoryName(dir),Root)&&Guid.TryParseExact(Path.GetFileName(dir),"N",out _);
    public static void CleanDownload(string dir)
    {
        try{
            if(!IsStage(dir))return;
            CheckNormal(dir);
            foreach(string part in new[]{"package.zip","release.json","UmiLink.exe","incomplete"}){
                var path=Path.Combine(dir,part);
                CheckNormal(path);
                if(!Paths.Equals(path,Environment.ProcessPath))File.Delete(path);
            }
            Directory.Delete(dir,false);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    internal static bool AlreadyInstalled(string dir,byte[] key,int current)
    {
        // A running installer holds a read handle on the ZIP. Only retire a
        // signed release at or below the version that actually restarted.
        try{
            var metadata=Path.Combine(dir,"release.json");
            var package=Path.Combine(dir,"package.zip");
            CheckNormal(metadata);CheckNormal(package);
            using var file=File.Open(metadata,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(file.Length is <1 or >ReleaseManifest.Limit)return false;
            var envelope=new byte[(int)file.Length];file.ReadExactly(envelope);
            var release=ReleaseManifest.Verify(envelope,key);
            if(release.Code>current)return false;
            using var unused=File.Open(package,FileMode.Open,FileAccess.Read,FileShare.None);
            return true;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or
            CryptographicException or System.Text.Json.JsonException or KeyNotFoundException or FormatException or InvalidOperationException or ArgumentException){
            return false;
        }
    }
    internal static async Task Prune()
    {
        try{
            if(!Directory.Exists(Root))return;
            CheckNormal(Root);
            // The previous helper exits just after the replacement app starts.
            // Give it time to close any handles without blocking the dashboard.
            var candidates=Directory.GetDirectories(Root).Where(IsStage).ToArray();
            if(candidates.Length==0)return;
            await Task.Delay(2500).ConfigureAwait(false);
            var key=ReleaseManifest.PublicKey();
            foreach(var dir in candidates){
                try{
                    CheckNormal(dir);
                    if(AlreadyInstalled(dir,key,ReleaseManifest.CurrentCode)||Directory.GetLastWriteTimeUtc(dir)<DateTime.UtcNow.AddDays(-2))
                        CleanDownload(dir);
                }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){}
            }
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){}
    }
    public static async Task Prepare(string staging,Func<bool> busy,CancellationToken stop)
    {
        if(!IsStage(staging)||!Paths.Equals(Path.GetFileName(Environment.ProcessPath),"UmiLink.exe"))throw new InvalidDataException();
        CheckNormal(staging);CheckNormal(Environment.ProcessPath!);
        string id=Path.GetFileName(staging),helper=Path.Combine(staging,"UmiLink.exe");
        using var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Signal(id,"ready"),out var first);
        using var go=new EventWaitHandle(false,EventResetMode.ManualReset,Signal(id,"go"),out var second);
        if(!first||!second)throw new InvalidOperationException();
        File.Copy(Environment.ProcessPath!,helper,false);
        using var process=Process.Start(new ProcessStartInfo(helper){
            WorkingDirectory=staging,UseShellExecute=false,CreateNoWindow=true,
            ArgumentList={"--apply-update",Environment.ProcessId.ToString(),id}
        })??throw new IOException();
        var timer=Stopwatch.StartNew();
        while(!ready.WaitOne(0)){
            if(process.HasExited||timer.Elapsed>TimeSpan.FromSeconds(45))throw new IOException();
            await Task.Delay(100,stop);
        }
        stop.ThrowIfCancellationRequested();
        if(busy())throw new InvalidOperationException();
        go.Set();
    }
    private static byte[] Digest(string path)
    {
        using var file=File.OpenRead(path);return SHA256.HashData(file);
    }
    // This mode has no network client and no caller-supplied destination. It
    // accepts a single signed, strictly newer archive next to its own executable.
    public static int Run(string[] args)
    {
        bool closing=false;string? original=null;
        try{
            if(args.Length!=3||!int.TryParse(args[1],out int pid)||!Guid.TryParseExact(args[2],"N",out _))return 2;
            string id=args[2],stage=Path.Combine(Root,id);
            if(!IsStage(stage)||!Paths.Equals(Environment.ProcessPath,Path.Combine(stage,"UmiLink.exe")))return 2;
            CheckNormal(Environment.ProcessPath!);
            using var ready=EventWaitHandle.OpenExisting(Signal(id,"ready"));
            using var go=EventWaitHandle.OpenExisting(Signal(id,"go"));
            using var parent=Process.GetProcessById(pid);
            string target=parent.MainModule?.FileName??throw new IOException();
            CheckNormal(target);
            if(!Paths.Equals(Path.GetFileName(target),"UmiLink.exe")||Paths.Equals(target,Environment.ProcessPath)||
               !CryptographicOperations.FixedTimeEquals(Digest(target),Digest(Environment.ProcessPath!)))return 2;
            string destination=Path.GetDirectoryName(target)!;
            var published=Path.Combine(stage,"release.json");CheckNormal(published);
            if(new FileInfo(published).Length>ReleaseManifest.Limit)return 2;
            var update=ReleaseManifest.Verify(File.ReadAllBytes(published));
            if(update.Code<=ReleaseManifest.CurrentCode)return 2;
            var package=Path.Combine(stage,"package.zip");CheckNormal(package);
            using var zip=File.Open(package,FileMode.Open,FileAccess.Read,FileShare.Read);
            update.Windows.Verify(zip);
            using var archive=new ZipArchive(zip,ZipArchiveMode.Read,true);
            using var files=new PreparedFiles(destination,id);
            files.Stage(archive);
            original=target;
            ready.Set();
            if(!go.WaitOne(25000)||!parent.WaitForExit(45000))return 3;
            closing=true;
            files.Install();
            Restart(target);
            files.Complete();
            return 0;
        }catch(Exception){
            if(closing&&original!=null){
                try{Restart(original);}catch{}
                System.Windows.MessageBox.Show("Không cập nhật được Umi Link. Kiểm tra thư mục ứng dụng và tải lại bản ZIP chính thức nếu cần.","Umi Link");
            }
            return 1;
        }
    }
    private static void Restart(string target)
    {
        using var child=Process.Start(new ProcessStartInfo(target){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(target)!});
        if(child==null)throw new IOException();
    }
    internal static string EntryName(ZipArchiveEntry entry)
    {
        const string prefix="Umi Link/";
        var name=entry.FullName;
        var attributes=entry.ExternalAttributes;
        if(name.Length>190||!name.StartsWith(prefix,StringComparison.Ordinal)||name.Contains("..",StringComparison.Ordinal)||
           (attributes&0x400)!=0||((attributes>>16)&0xf000)==0xa000||entry.Length is <=0 or >209715200)
            throw new InvalidDataException();
        var relative=name[prefix.Length..];
        if(!Allowed.IsMatch(relative))throw new InvalidDataException();
        return relative.Replace('/',Path.DirectorySeparatorChar);
    }
    // Write each new file on the target volume before the app quits. Replace
    // atomically per file, executable last. Unknown files are never enumerated.
    internal sealed class PreparedFiles(string destination,string id) : IDisposable
    {
        private sealed record Entry(string Target,string Temp,string Backup,bool Existed);
        private readonly List<Entry> files=[];
        private readonly Stack<Entry> written=[];
        private bool complete;
        public void Stage(ZipArchive archive)
        {
            if(!Guid.TryParseExact(id,"N",out _)||archive.Entries.Count is <1 or >200)throw new InvalidDataException();
            var names=new HashSet<string>(Paths);
            long total=0;
            foreach(var entry in archive.Entries){
                var relative=EntryName(entry);
                if(!names.Add(relative)||(total+=entry.Length)>300*1024*1024)throw new InvalidDataException();
                string target=Path.Combine(destination,relative);
                CheckNormal(target);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                string suffix=".umi-"+id;
                var item=new Entry(target,target+suffix+".tmp",target+suffix+".bak",File.Exists(target));
                if(File.Exists(item.Backup))throw new InvalidDataException();
                using var output=new FileStream(item.Temp,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                files.Add(item);
                using var input=entry.Open();
                byte[] buffer=new byte[65536];long remaining=entry.Length;
                while(remaining>0){
                    int read=input.Read(buffer,0,(int)Math.Min(remaining,buffer.Length));
                    if(read==0)throw new InvalidDataException();
                    output.Write(buffer,0,read);remaining-=read;
                }
                if(input.ReadByte()!=-1)throw new InvalidDataException();
                output.Flush(true);
            }
            if(!names.Contains("UmiLink.exe")||!names.Contains("UmiLink.apk"))throw new InvalidDataException();
        }
        public void Install()
        {
            foreach(var item in files.OrderBy(f=>Paths.Equals(Path.GetFileName(f.Target),"UmiLink.exe"))){
                CheckNormal(item.Target);CheckNormal(item.Temp);CheckNormal(item.Backup);
                if(item.Existed)File.Replace(item.Temp,item.Target,item.Backup,true);
                else File.Move(item.Temp,item.Target,false);
                written.Push(item);
            }
        }
        public void Complete()=>complete=true;
        public void Dispose()
        {
            while(written.TryPop(out var item)){
                try{
                    if(complete){if(item.Existed)File.Delete(item.Backup);}
                    else if(item.Existed)File.Move(item.Backup,item.Target,true);
                    else File.Delete(item.Target);
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            foreach(var item in files)try{File.Delete(item.Temp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
