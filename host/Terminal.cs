using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace UmiLink;

// One visible approval per exact, single-line command. No terminal daemon,
// interactive stdin, saved commands, auto-accept or elevation.
internal static class UserTerminal
{
    internal const int MaxCommand=1200,MaxOutput=32000;
    internal sealed record Result(string Output,int? ExitCode,string Message,bool Cut=false);
    internal static bool Valid(string text)=>text.Length is >0 and <=MaxCommand&&!string.IsNullOrWhiteSpace(text)&&
        !Regex.IsMatch(text,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]");
    internal static bool StandardUser()
    {
        using var user=WindowsIdentity.GetCurrent();
        return !user.IsSystem&&!user.IsAnonymous&&!user.IsGuest&&
            !new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator);
    }
    internal static async Task<Result> Run(string command,CancellationToken cancel)
    {
        if(!Valid(command)||!StandardUser())return new("",null,"Mở Umi Link bằng tài khoản thông thường để dùng Terminal.");
        cancel.ThrowIfCancellationRequested();
        var shell=Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe");
        var start=new ProcessStartInfo(shell){
            WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
            RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
        };
        // Avoid forwarding runtime and service credentials from the launcher.
        string[] keep=["SystemRoot","WINDIR","PATH","PATHEXT","TEMP","TMP","USERPROFILE","HOMEDRIVE","HOMEPATH",
            "USERNAME","USERDOMAIN","COMPUTERNAME","COMSPEC","ProgramFiles","ProgramFiles(x86)","ProgramData",
            "LOCALAPPDATA","APPDATA","PROCESSOR_ARCHITECTURE","OS","PSModulePath","PUBLIC"];
        foreach(var key in start.Environment.Keys.Where(k=>!keep.Contains(k,StringComparer.OrdinalIgnoreCase)).ToArray())start.Environment.Remove(key);
        foreach(var arg in new[]{"-NoLogo","-NoProfile","-NonInteractive","-Command",
            "[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)\n"+command})start.ArgumentList.Add(arg);
        using var process=new Process{StartInfo=start};
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(30000);
        var output=new StringBuilder();
        bool cut=false;
        async Task Read(StreamReader reader)
        {
            char[] block=new char[2048];
            while(true){
                int n=await reader.ReadAsync(block.AsMemory(),timeout.Token);
                if(n==0)return;
                lock(output){
                    int take=Math.Min(n,MaxOutput-output.Length);
                    if(take>0)output.Append(block,0,take);
                    if(take<n)cut=true;
                }
            }
        }
        try{
            if(!process.Start())throw new IOException();
            process.StandardInput.Close();
            await Task.WhenAll(Read(process.StandardOutput),Read(process.StandardError),process.WaitForExitAsync(timeout.Token))
                .WaitAsync(timeout.Token);
            return new(ActivityView.Clean(output.ToString()).TrimEnd(),process.ExitCode,"",cut);
        }catch(OperationCanceledException){return new("",null,cancel.IsCancellationRequested?"Đã hủy lệnh.":"Dừng sau 30 giây.");}
        catch(Exception){return new("",null,"Không chạy được PowerShell bằng quyền người dùng.");}
        finally{try{if(!process.HasExited)process.Kill(true);}catch(Exception){}}
    }
}

internal sealed class TerminalBroker(Func<Wire,bool> permitted):IDisposable
{
    private sealed record Work(Wire Peer,string Rid,string Ticket,string Command,bool OnPc,CancellationTokenSource Cancel);
    private readonly object gate=new();
    private Work? current;
    private long last;
    private bool running,closed;
    internal event Action<object>? Local;
    internal event Action? Prompt;
    internal bool Busy{get{lock(gate)return current!=null;}}
    internal void ReplayConsent()
    {
        lock(gate){
            if(!closed&&!running&&current is {OnPc:true} w&&permitted(w.Peer))
                Local?.Invoke(new{kind="terminalConsent",ticket=w.Ticket,name=w.Peer.Name,via=w.Peer.Via,command=w.Command});
        }
    }
    private static object Packet(string rid,UserTerminal.Result data)=>new{kind="terminalResult",rid,data.Output,data.ExitCode,data.Message,data.Cut};
    private void End(Work work,UserTerminal.Result data)
    {
        lock(gate){
            if(current!=work)return;
            current=null;running=false;
            work.Cancel.Cancel();work.Cancel.Dispose();
            if(work.OnPc){
                Local?.Invoke(new{kind="terminalDismiss",ticket=work.Ticket});
                if(permitted(work.Peer))work.Peer.Send(Packet(work.Rid,data));
            }else Local?.Invoke(Packet(work.Rid,data));
        }
    }
    private async Task Timeout(Work work,CancellationToken token)
    {
        try{await Task.Delay(work.OnPc?50000:85000,token);}
        catch(OperationCanceledException){return;}
        lock(gate)if(!running&&current==work)End(work,new("",null,"Yêu cầu đã hết hạn. Chưa có xác nhận chạy lệnh."));
    }
    internal void Request(Wire peer,JsonElement packet,bool onPc)
    {
        var rid=packet.Str("rid",80);string command=packet.Str("command",UserTerminal.MaxCommand+1);
        void Error(string text){
            object data=Packet(rid,new("",null,text));
            if(onPc)peer.Send(data);else Local?.Invoke(data);
        }
        lock(gate){
            if(closed||!Guid.TryParseExact(rid,"D",out _)||!UserTerminal.Valid(command)){Error("Nhập một dòng lệnh hợp lệ, tối đa 1.200 ký tự.");return;}
            if(!permitted(peer)){Error("Hãy cấp quyền Terminal riêng cho thiết bị này trên PC và cập nhật cả hai ứng dụng.");return;}
            if(current!=null||Environment.TickCount64-last<1500&&last!=0){Error("Một yêu cầu khác đang được xử lý. Hãy thử lại sau.");return;}
            if(onPc&&!UserTerminal.StandardUser()){Error("PC đang chạy Umi Link với quyền cao. Hãy mở lại bằng quyền người dùng.");return;}
            last=Environment.TickCount64;
            var work=current=new(peer,rid,Json.Id(),command,onPc,new CancellationTokenSource());
            _=Timeout(work,work.Cancel.Token);
            if(onPc){
                Local?.Invoke(new{kind="terminalConsent",ticket=work.Ticket,name=peer.Name,via=peer.Via,command});
                Prompt?.Invoke();
            }else peer.Send(new{kind="terminalRequest",rid,ticket=work.Ticket,command});
        }
    }
    // Only the local Windows shell can call this. A peer never receives the
    // local consent ticket. Neither the app nor the wire may replace the text.
    internal async Task Decide(string ticket,bool accept)
    {
        Work work;CancellationToken token;
        lock(gate){
            if(current is not {OnPc:true} w||w.Ticket!=ticket||running)return;
            work=w;
            if(!accept||!permitted(work.Peer)||Environment.TickCount64-last>50000){
                End(work,new("",null,"PC đã từ chối hoặc yêu cầu đã hết hạn."));return;
            }
            running=true;token=work.Cancel.Token;
            Local?.Invoke(new{kind="terminalDismiss",ticket=work.Ticket});
        }
        UserTerminal.Result result;
        try{result=await Task.Run(()=>permitted(work.Peer)&&!token.IsCancellationRequested?
            UserTerminal.Run(work.Command,token):Task.FromResult(new UserTerminal.Result("",null,"Đã thu hồi quyền.")));}
        catch(Exception){result=new("",null,"Đã dừng lệnh.");}
        End(work,result);
    }
    internal void Returned(Wire peer,JsonElement p)
    {
        lock(gate){
            if(current is not {OnPc:false} job||job.Peer!=peer||p.Str("ticket",80)!=job.Ticket||
               p.Str("rid",80)!=job.Rid||!permitted(peer))return;
            int? code=p.Get("exitCode").ValueKind==JsonValueKind.Number&&p.Get("exitCode").TryGetInt32(out int n)?n:null;
            End(job,new(ActivityView.Clean(p.Str("output",UserTerminal.MaxOutput)),code,
                ActivityView.Clean(p.Str("message",240)),p.Is("cut")));
        }
    }
    internal void Cancel(Wire peer)
    {
        lock(gate)if(current is {} work&&work.Peer==peer){
            if(!work.OnPc&&peer.Open)peer.Send(new{kind="terminalCancel",ticket=work.Ticket});
            End(work,new("",null,"Đã dừng do ngắt kết nối hoặc thu hồi quyền."));
        }
    }
    public void Dispose(){lock(gate){closed=true;if(current is {} work)Cancel(work.Peer);}}
}

internal sealed partial class LinkServer
{
    private TerminalBroker? terminal;
    internal TerminalBroker Terminal=>terminal??=new(w=>w.SupportsTerminal&&Allowed(w)&&
        storage.Current.Paired.Any(d=>d.Kid==w.Kid&&d.Terminal));
    internal void RunOnPhone(JsonElement p)
    {
        if(!peers.TryGetValue(p.Str("kid",75),out var peer)||!Allowed(peer))throw new InvalidOperationException("Điện thoại chưa kết nối.");
        Terminal.Request(peer,p,false);
    }
}
