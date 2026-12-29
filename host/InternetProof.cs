using System.Security.Cryptography;
using System.Text;

namespace UmiLink;

// A per-device key provisioned over a local authenticated session. It is
// independent of the encrypted address book and of the power-approval key.
internal static class InternetProof
{
    public static string NewKey()=>Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    public static bool ValidKey(string? key)
    {
        Span<byte> decoded=stackalloc byte[32];
        try{return key is {Length:44}&&Convert.TryFromBase64String(key,decoded,out int n)&&n==32;}
        finally{CryptographicOperations.ZeroMemory(decoded);}
    }
    internal static byte[] Input(string pc,string phone,string challenge)=>
        Encoding.ASCII.GetBytes($"UmiLink/remote/2|{pc}|{phone}|{challenge}");
    public static bool Verify(string key,string pc,string phone,string challenge,string response)
    {
        if(!ValidKey(key)||!ValidKey(challenge)||!ValidKey(response))return false;
        byte[] secret=Convert.FromBase64String(key);
        try{
            var expected=HMACSHA256.HashData(secret,Input(pc,phone,challenge));
            return CryptographicOperations.FixedTimeEquals(expected,Convert.FromBase64String(response));
        }finally{CryptographicOperations.ZeroMemory(secret);}
    }
    public static async Task<bool> Authenticate(Stream tls,string key,string pc,string phone,CancellationToken ct)
    {
        if(!ValidKey(key))return false;
        string nonce=NewKey();
        await Wire.Write(tls,Json.Bytes(new{kind="remoteProof",nonce}),ct);
        var p=await Wire.Read(tls,ct,512);
        return p.Str("op")=="remoteProof"&&Verify(key,pc,phone,nonce,p.Str("proof",50));
    }
}
