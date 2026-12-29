using System.Diagnostics;
using System.Runtime.InteropServices;
using System.ComponentModel;

namespace UmiLink;

// All actions are constant, local Windows operations. A peer can never supply
// a program name, command line, timer length, privilege or target computer.
internal sealed class PowerControl(Func<string,Task> execute,TimeProvider? clock=null) : IDisposable
{
    internal sealed record Challenge(string Token,string Action,long Expires);
    private sealed record Pending(string Owner,string Name,string Action,long Start,long Due,Func<bool> Allowed,CancellationTokenSource Timer);
    private readonly Dictionary<string,Challenge> challenges=new();
    private readonly object gate=new();
    private readonly TimeProvider time=clock??TimeProvider.System;
    private Pending? current;
    private bool stopped,executing;
    public event Action? Changed;
    public event Action<string>? Notice;
    public static int Delay(string action)=>action switch{"lock"=>5,"sleep"=>15,"shutdown" or "restart"=>30,_=>0};
    public static string Label(string action)=>action switch{"lock"=>"Khóa máy","sleep"=>"Ngủ","shutdown"=>"Tắt máy","restart"=>"Khởi động lại",_=>""};
    public bool Waiting { get {lock(gate)return current!=null;} }
    public object? View(string? session=null)
    {
        lock(gate){
            if(current is not {} item)return null;
            return new {mine=session==null||item.Owner==session,action=item.Action,name=item.Name,remain=Math.Max(0,item.Due-time.GetUtcNow().ToUnixTimeMilliseconds()),seconds=Delay(item.Action)};
        }
    }
    private void Check(string action,Func<bool> authorized)
    {
        if(stopped||!authorized())throw new InvalidOperationException("PC chưa cấp quyền điều khiển nguồn cho điện thoại này.");
        if(Delay(action)==0)throw new InvalidOperationException("Thao tác này không được hỗ trợ.");
        if(current!=null||executing)throw new InvalidOperationException("PC đang chuẩn bị thực hiện một thao tác khác.");
    }
    public Challenge Prepare(string session,string action,Func<bool> authorized)
    {
        lock(gate){
            Check(action,authorized);
            return challenges[session]=new Challenge(Json.Id(),action,time.GetUtcNow().ToUnixTimeMilliseconds()+60000);
        }
    }
    public void Confirm(string session,string name,string action,string token,Func<bool> authorized)
    {
        Pending item;
        lock(gate){
            Check(action,authorized);
            long now=time.GetUtcNow().ToUnixTimeMilliseconds();
            if(!challenges.Remove(session,out var proof)||token!=proof.Token||proof.Action!=action||proof.Expires<=now)
                throw new InvalidOperationException("Xác nhận đã hết hạn. Hãy thử lại.");
            challenges.Clear();
            current=item=new(session,name,action,now,now+Delay(action)*1000,authorized,new CancellationTokenSource());
        }
        _=Wait(item);
        Changed?.Invoke();
        Notice?.Invoke(name+" · "+Label(action)+" sau "+Delay(action)+" giây.");
    }
    private async Task Wait(Pending item)
    {
        bool started=false;
        try{
            await Task.Delay(TimeSpan.FromSeconds(Delay(item.Action)),time,item.Timer.Token);
            lock(gate){
                if(stopped||current!=item||item.Timer.IsCancellationRequested)return;
                current=null;
                if(!item.Allowed()||time.GetUtcNow().ToUnixTimeMilliseconds()>item.Due+3500)return;
                started=executing=true;
            }
            Changed?.Invoke();
            if(!stopped&&item.Allowed())await execute(item.Action);
        }
        catch(OperationCanceledException){}
        catch(Exception){Notice?.Invoke("Windows chưa thực hiện được thao tác "+Label(item.Action).ToLowerInvariant()+".");}
        finally{
            lock(gate){if(current==item)current=null;if(started)executing=false;}
            item.Timer.Dispose();
            Changed?.Invoke();
        }
    }
    // Revocation and transport changes invalidate both the confirmation and
    // any pending countdown. A reconnect cannot replay either.
    public bool Cancel(string? owner=null)
    {
        lock(gate){
            if(owner==null)challenges.Clear();else challenges.Remove(owner);
            if(current is not {} item||owner!=null&&owner!=item.Owner)return false;
            current=null;item.Timer.Cancel();
        }
        Changed?.Invoke();Notice?.Invoke("Đã hủy thao tác nguồn.");return true;
    }
    public void Recheck()
    {
        string? invalid=null;
        lock(gate){if(current is {} item&&!item.Allowed())invalid=item.Owner;}
        if(invalid!=null)Cancel(invalid);
    }
    public void Dispose(){lock(gate)stopped=true;Cancel();}
}

internal static class WindowsPower
{
    [DllImport("user32.dll",SetLastError=true)]private static extern bool LockWorkStation();
    public static async Task Execute(string action)
    {
        switch(action){
            case "lock":
                if(!LockWorkStation())throw new Win32Exception();
                return;
            case "sleep":
                if(!System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend,false,false))
                    throw new Win32Exception();
                return;
            case "shutdown":case "restart":
                // The application owns the cancellable countdown. /t 0 avoids
                // Windows' implicit /f for a non-zero shutdown.exe timeout.
                var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"shutdown.exe")){
                    UseShellExecute=false,CreateNoWindow=true
                };
                info.ArgumentList.Add(action=="shutdown"?"/s":"/r");
                info.ArgumentList.Add("/t");info.ArgumentList.Add("0");
                using(var process=Process.Start(info)??throw new IOException()){
                    await process.WaitForExitAsync();
                    if(process.ExitCode!=0)throw new Win32Exception();
                }
                return;
            default:throw new InvalidOperationException();
        }
    }
}
