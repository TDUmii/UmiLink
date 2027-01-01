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
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(nint hwnd);
    [DllImport("user32.dll")] private static extern nint OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(nint desktop);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern bool GetUserObjectInformation(nint obj,int index,StringBuilder name,uint bytes,out uint needed);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint hwnd,uint attribute,out uint value,uint size);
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
    // Only for explicitly confirmed, directly invokable controls. Chromium
    // may activate its window. Never use for automatic input, typing or menus.
    internal static bool CanPress(nint owner)
    {
        if(owner==0||!IsWindow(owner)||!IsWindowVisible(owner)||!IsWindowEnabled(owner)||IsIconic(owner)||
            GetForegroundWindow()==0||DwmGetWindowAttribute(owner,14,out uint cloaked,sizeof(uint))!=0||cloaked!=0)return false;
        return InteractiveDesktop();
    }
    internal static bool InteractiveDesktop()
    {
        var desktop=OpenInputDesktop(0,false,1); // DESKTOP_READOBJECTS
        if(desktop==0)return false;
        try{
            var name=new StringBuilder(128);
            return GetUserObjectInformation(desktop,2,name,(uint)name.Capacity*2,out _)&&
                string.Equals(name.ToString(),"Default",StringComparison.OrdinalIgnoreCase);
        }finally{CloseDesktop(desktop);}
    }
    // Only a local click may directly restore this HWND. Desktop-first
    // messages use a separately authorized, package-targeted thread URI.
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
