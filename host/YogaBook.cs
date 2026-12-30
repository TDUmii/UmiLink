using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace UmiLink;

// Only Windows can choose a physical tablet. The phone sees neither its serial
// nor an ADB selector. A reconnect gets a new transport ID, even on the same port.
internal sealed class YogaBook
{
    internal const string SleepAction="yogaSleep";
    internal const string Model="Lenovo YB1-X90F";
    internal sealed record Binding(string Digest);
    internal sealed record Result(string State,bool Changed=false);
    private sealed record Target(string Transport,string Serial,string Digest);
    private readonly Storage store;
    private readonly Func<string[],CancellationToken,Task<string>> adb;
    private readonly string file;
    private readonly SemaphoreSlim exclusive=new(1,1);
    private readonly object policy=new();
    private long revision;
    private volatile Binding? binding;
    internal Binding? Bound=>binding;
    internal YogaBook(Storage storage,Func<string[],CancellationToken,Task<string>> run)
    {
        store=storage;adb=run;
        file=Path.Combine(store.Dir,"yoga-book.dat");
        try{
            if(File.Exists(file)&&Storage.Load(file) is {Length:32} bytes)binding=new(Convert.ToHexString(bytes));
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or CryptographicException){}
    }
    private static InvalidOperationException Offline()=>new("Kiểm tra cáp Yoga Book và quyền gỡ lỗi USB trên PC.");
    private static InvalidOperationException Wrong()=>new("Thiết bị USB không khớp Yoga Book đã chọn trên PC.");
    private static InvalidOperationException Denied()=>new("Quyền điều khiển Yoga Book đã thay đổi. Hãy kiểm tra lại trên PC.");
    private void CheckUsb()
    {
        if(!store.Current.Usb||store.Current.Paused)throw new InvalidOperationException("Bật kết nối USB trong Umi Link trên PC.");
    }
    private async Task<Target> Identify(CancellationToken ct)
    {
        CheckUsb();
        // -d only selects a physical USB transport. Never choose the first row
        // of 'devices', which can also contain network and emulator endpoints.
        var serial=await adb(["-d","get-serialno"],ct);
        if(!Regex.IsMatch(serial,@"\A[a-zA-Z0-9_.-]{4,80}\z")||serial=="unknown")throw Offline();
        var rows=(await adb(["devices","-l"],ct)).Split('\n')
            .Select(line=>line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries))
            .Where(cols=>cols.Length>=2&&cols[0]==serial).ToArray();
        if(rows.Length!=1||rows[0][1]!="device")throw Offline();
        var fields=rows[0];
        var ids=fields.Where(x=>x.StartsWith("transport_id:",StringComparison.Ordinal)).ToArray();
        if(ids.Length!=1||!Regex.IsMatch(ids[0],@"\Atransport_id:[1-9][0-9]{0,17}\z"))throw Offline();
        if(!fields.Contains("model:Lenovo_YB1_X90F")||!fields.Contains("device:yeti"))throw Wrong();
        var id=ids[0]["transport_id:".Length..];
        if(await adb(["-t",id,"get-serialno"],ct)!=serial||
           await adb(["-t",id,"shell","getprop","ro.product.model"],ct)!=Model)throw Wrong();
        var digest=SHA256.HashData(Encoding.UTF8.GetBytes("UmiLink/yoga/1|"+store.Key+"|"+serial));
        return new(id,serial,Convert.ToHexString(digest));
    }
    private async Task<T> Run<T>(Func<CancellationToken,Task<T>> work)
    {
        if(!await exclusive.WaitAsync(0))throw new InvalidOperationException("Yoga Book đang được kiểm tra. Thử lại sau giây lát.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try{return await work(timeout.Token);}
        catch(IOException e)when(e.Message.Contains("more than one",StringComparison.OrdinalIgnoreCase))
        {throw new InvalidOperationException("Có nhiều máy Android qua USB. Chỉ giữ Yoga Book kết nối rồi thử lại.");}
        catch(Exception e)when(e is TimeoutException or OperationCanceledException or IOException or
            UnauthorizedAccessException or System.ComponentModel.Win32Exception or CryptographicException)
        {throw Offline();}
        finally{exclusive.Release();}
    }
    internal async Task Configure(bool enable)
    {
        if(!enable){
            // Revocation takes effect even while an ADB read is in flight.
            lock(policy){
                revision++;
                binding=null;
                Storage.Save(file,[]);
            }
            return;
        }
        long requested;
        lock(policy)requested=revision;
        await Run(async ct=>{
            if(binding!=null)throw new InvalidOperationException("Tắt liên kết Yoga Book cũ trước khi chọn máy khác.");
            var current=await Identify(ct);
            lock(policy){
                if(requested!=revision)throw Denied();
                ct.ThrowIfCancellationRequested();
                CheckUsb();
                Storage.Save(file,Convert.FromHexString(current.Digest));
                binding=new(current.Digest);
                revision++;
            }
            return true;
        });
    }
    internal static string State(string report)
    {
        var wake=Regex.Match(report,@"(?m)^\s*mWakefulness=(\w+)[ \t]*\r?$").Groups[1].Value;
        var screen=Regex.Match(report,@"(?m)^\s*Display Power: state=(\w+)[ \t]*\r?$").Groups[1].Value;
        return wake switch{
            "Asleep" when screen!="ON"=>"asleep",
            "Dozing" when screen=="OFF"=>"asleep",
            "Awake" or "Dreaming"=>"awake",
            _=>"unknown"
        };
    }
    internal Task<Result> Inspect(Binding expected,bool sleep,Func<bool> permitted)=>Run(async ct=>{
        void Check(){
            ct.ThrowIfCancellationRequested();
            CheckUsb();
            if(!ReferenceEquals(expected,binding)||!permitted())throw Denied();
        }
        Check();
        var target=await Identify(ct);
        if(target.Digest!=expected.Digest)throw Wrong();
        async Task<string> Read(){
            Check();
            var state=State(await adb(["-t",target.Transport,"shell","dumpsys","power"],ct));
            Check();return state;
        }
        var before=await Read();
        if(!sleep||before!="awake")return new Result(before);
        // No power toggle and no fallback. Verify both the selected USB device
        // and the exact transport again immediately before the only write.
        if(await adb(["-d","get-serialno"],ct)!=target.Serial||
           await adb(["-t",target.Transport,"get-serialno"],ct)!=target.Serial)throw Wrong();
        Check();
        await adb(["-t",target.Transport,"shell","input","keyevent","223"],ct);
        foreach(var ms in new[]{300,600,950}){
            await Task.Delay(ms,ct);
            if(await Read()=="asleep")return new Result("asleep",true);
        }
        throw new InvalidOperationException("Chưa xác nhận Yoga Book đã ngủ. Hãy kiểm tra lại trạng thái.");
    });
}
