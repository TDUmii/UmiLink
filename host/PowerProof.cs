using System.Security.Cryptography;
using System.Text;

namespace UmiLink;

internal static class PowerProof
{
    public static bool ValidKey(string spki)
    {
        if(spki.Length is <80 or >220)return false;
        try{
            using var key=ECDsa.Create();
            var blob=Convert.FromBase64String(spki);
            key.ImportSubjectPublicKeyInfo(blob,out int read);
            return read==blob.Length&&key.KeySize==256&&key.ExportParameters(false).Curve.Oid.Value=="1.2.840.10045.3.1.7";
        }catch(Exception e)when(e is ArgumentException or FormatException or CryptographicException){return false;}
    }
    public static byte[] Body(string server,string device,string action,string token)=>
        Encoding.ASCII.GetBytes($"UmiLink/power/1|{server}|{device}|{action}|{token}");
    public static bool Verify(string spki,string server,string device,string action,string token,string signature)
    {
        if(!ValidKey(spki)||token.Length!=24||(action!=YogaBook.SleepAction&&PowerControl.Delay(action)==0)||signature.Length is <80 or >124)return false;
        try{
            using var key=ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(spki),out _);
            return key.VerifyData(Body(server,device,action,token),Convert.FromBase64String(signature),HashAlgorithmName.SHA256,DSASignatureFormat.Rfc3279DerSequence);
        }catch(Exception e)when(e is ArgumentException or FormatException or CryptographicException){return false;}
    }
}
