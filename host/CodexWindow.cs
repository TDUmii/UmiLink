using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace UmiLink;

// The question responder accepts a structured answer for a visible Codex form.
// No capture, window handle, keyboard stroke or pointer position is accepted from Android.
internal sealed class CodexWindow : IDisposable
{
    [DllImport("user32.dll")] private static extern bool IsWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetClassName(nint hwnd,StringBuilder name,int size);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd,out uint pid);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint hwnd,int show);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    private readonly Process process;
    private readonly int pid;
    public readonly nint Hwnd;
    internal CodexWindow(Process p,nint hwnd){process=p;pid=p.Id;Hwnd=hwnd;}
    public bool Minimized=>IsIconic(Hwnd);
    public bool Valid
    {
        get
        {
            try {return !process.HasExited&&IsWindow(Hwnd)&&IsWindowVisible(Hwnd)&&GetWindowThreadProcessId(Hwnd,out var id)!=0&&id==pid;}
            catch {return false;}
        }
    }
    internal static bool SameForeground(nint owner,nint front,bool minimized)=>owner!=0&&owner==front&&!minimized;
    internal static bool CanInteract(nint owner)=>SameForeground(owner,GetForegroundWindow(),IsIconic(owner));
    internal bool Foreground=>Valid&&CanInteract(Hwnd);
    // Used only by an explicit local Windows click. No wire handler may
    // activate, restore or navigate the user's Codex window.
    public void OpenByUser(){if(!Valid)return;if(Minimized)ShowWindowAsync(Hwnd,9);SetForegroundWindow(Hwnd);}
    public static CodexWindow? Find()
    {
        foreach(var proc in Process.GetProcessesByName("ChatGPT").Concat(Process.GetProcessesByName("Codex")))
        {
            try
            {
                var hwnd=proc.MainWindowHandle;
                if(hwnd==0||!IsWindowVisible(hwnd))continue;
                var path=proc.MainModule?.FileName??"";
                if(!IsCodexDesktopPath(path))continue;
                var name=new StringBuilder(100);GetClassName(hwnd,name,name.Capacity);
                if(!name.ToString().StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal))continue;
                return new(Process.GetProcessById(proc.Id),hwnd);
            }
            catch{}
            finally{proc.Dispose();}
        }
        return null;
    }
    internal static bool IsCodexDesktopPath(string path)
    {
        var store=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps")+@"\";
        return path.StartsWith(store,StringComparison.OrdinalIgnoreCase)&&Regex.IsMatch(path[store.Length..],
            @"^OpenAI\.Codex_[^\\]+__2p2nqsd0c76g0\\app\\(ChatGPT|Codex)\.exe$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    public void Dispose()=>process.Dispose();
}
