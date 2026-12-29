using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace UmiLink;

// The six digits locate a willing phone on this LAN. They are deliberately
// never treated as authorization. Matching the TLS peer and both approvals
// are separate steps. No peer identity is broadcast by this discovery flow.
internal sealed record InviteTarget(IPAddress Address,string Binding,long Until)
{
    private static string Digest(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(text)));
    internal static string Bind(string phone,string token)=>Digest("UmiLink/invite/2|"+phone+"|"+token);
    internal static string Find(string nonce,string digits)=>Digest("UmiLink/find/2|"+nonce+"|"+digits);
    private static bool Hex(string text)=>Regex.IsMatch(text,@"\A[A-F0-9]{64}\z");
    public bool Matches(string kid,string token,long now)=>now<Until&&Regex.IsMatch(token,@"\A[A-F0-9]{32}\z")&&
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Binding),Encoding.ASCII.GetBytes(Bind(kid,token)));
    public static bool OnLan(IPAddress ip,LinkServer.Adapter a)
    {
        if(!a.Includes(ip)||ip.Equals(a.Broadcast))return false;
        var bytes=ip.GetAddressBytes();var mask=a.Mask.GetAddressBytes();
        if(!bytes.Zip(mask).Any(t=>(t.First & ~t.Second)!=0))return false;
        return bytes[0]==10||bytes[0]==172&&bytes[1] is >=16 and <=31||bytes[0]==192&&bytes[1]==168;
    }
    public static InviteTarget ParseQr(string raw,IReadOnlyList<LinkServer.Adapter> adapters,long now)
    {
        if(raw.Length>128)throw new InvalidOperationException("Mã QR quá dài.");
        var parts=raw.Split('|');
        if(parts.Length!=4||parts[0]!="UMILINK2"||!IPAddress.TryParse(parts[1],out var ip)||
            ip.ToString()!=parts[1]||!Hex(parts[2])||!Regex.IsMatch(parts[3],@"\A[0-9]{13}\z")||
            !long.TryParse(parts[3],out var until))throw new InvalidOperationException("Cần mã QR ghép máy của Umi Link.");
        if(until<=now||until>now+150000)throw new InvalidOperationException("Mã đã hết hạn hoặc hai máy lệch giờ. Hãy tạo lại mã.");
        if(!adapters.Any(a=>OnLan(ip,a)))throw new InvalidOperationException("Điện thoại cần cùng mạng nội bộ với PC.");
        return new(ip,parts[2],Math.Min(until,now+120000));
    }
    public static InviteTarget? ParseReply(string raw,string nonce,string digits,IPAddress ip,LinkServer.Adapter adapter,long until)
    {
        if(raw.Length>190||!OnLan(ip,adapter))return null;
        var p=raw.Split('|');
        if(p.Length!=5||p[0]!="UML2"||p[1]!="OFFER"||p[2]!=nonce||!Hex(p[3])||!Hex(p[4])||p[3]!=Find(nonce,digits))return null;
        return new InviteTarget(ip,p[4],until);
    }
}

internal sealed partial class LinkServer
{
    private sealed record Lookup(string Nonce,string Code,long Until,TaskCompletionSource<InviteTarget> Found);
    private Lookup? lookup;
    private readonly Queue<long> searches=new();
    private long pairingGeneration;
    private void StopFindingLocked()
    {
        lookup?.Found.TrySetCanceled();lookup=null;pairingGeneration++;
    }
    public void CancelFind()
    {
        lock(guard){StopFindingLocked();}
    }
    private void CheckPairingLocked()
    {
        if(!Lan||adapters.Length==0)throw new InvalidOperationException("Bật Wi-Fi / LAN trên PC và dùng cùng mạng với điện thoại.");
        if(request!=null)throw new InvalidOperationException("Đang chờ xác nhận một điện thoại.");
        while(searches.TryPeek(out var at)&&Json.Now-at>=60000)searches.Dequeue();
        if(searches.Count>=8)throw new InvalidOperationException("Quá nhiều lần thử. Vui lòng chờ một phút.");
        searches.Enqueue(Json.Now);
        StopFindingLocked();
        window=Json.Now+180000;
    }
    public async Task PairBy(string code,string qr)
    {
        Lookup? search=null;InviteTarget? target=null;long generation;
        if(qr!="")target=InviteTarget.ParseQr(qr,adapters,Json.Now);
        else if(!Regex.IsMatch(code,@"\A[0-9]{6}\z"))throw new InvalidOperationException("Nhập đủ 6 chữ số trên điện thoại.");
        lock(guard){
            CheckPairingLocked();generation=pairingGeneration;
            if(target==null)search=lookup=new Lookup(Json.Id(),code,Json.Now+14000,new(TaskCreationOptions.RunContinuationsAsynchronously));
        }
        Changed?.Invoke();
        try{
            if(search!=null)target=await search.Found.Task.WaitAsync(TimeSpan.FromSeconds(14),exit.Token);
            lock(guard){
                if(generation!=pairingGeneration||window<Json.Now||!Lan)return;
                lookup=null;
            }
            if(target==null||target.Until<=Json.Now)throw new InvalidOperationException("Mã đã hết hạn.");
            var adapter=adapters.FirstOrDefault(a=>InviteTarget.OnLan(target.Address,a));
            if(adapter==null)throw new InvalidOperationException("Mạng đã thay đổi. Tạo lại mã trên điện thoại.");
            if(peers.Values.Any(w=>w.Open&&w.Via=="wifi"&&w.Address==target.Address.ToString()))
                throw new InvalidOperationException("Điện thoại đang kết nối.");
            await Dial(adapter,target.Address,true,target,generation);
        }catch(TimeoutException){throw new InvalidOperationException("Không tìm thấy mã. Kiểm tra Wi-Fi hoặc quét QR trên điện thoại.");}
        catch(OperationCanceledException){}
        finally{lock(guard){if(lookup==search)lookup=null;}}
    }
    private async Task SendLookup(System.Net.Sockets.UdpClient udp,IPEndPoint broadcast,CancellationToken ct)
    {
        Lookup? s;lock(guard)s=lookup;
        if(s!=null&&s.Until>Json.Now&&window>Json.Now)
            await udp.SendAsync(Encoding.ASCII.GetBytes("UML2|FIND|"+s.Nonce),broadcast,ct);
    }
    private void ReceiveLookup(string text,IPAddress ip,Adapter adapter)
    {
        Lookup? s;lock(guard)s=lookup;
        if(s==null||s.Until<=Json.Now||window<Json.Now)return;
        var target=InviteTarget.ParseReply(text,s.Nonce,s.Code,ip,adapter,s.Until);
        if(target!=null)s.Found.TrySetResult(target);
    }
}
