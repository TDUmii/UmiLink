using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace UmiLink;

// The manifest authenticates bytes and versions. It can never choose a host,
// installer command, installation folder, application ID, or archive path.
internal sealed record ReleaseManifest(string Version,int Code,ReleaseFile Windows,ReleaseFile Android)
{
    public ReleaseFile? Setup {get;init;}
    public const string Releases="https://github.com/TDUmii/UmiLink/releases";
    public const string Latest=Releases+"/latest/download/UmiLink.update.json";
    public const int Limit=8192;
    public string Download=>Releases+"/download/v"+Version+"/UmiLink-Windows-x64.zip";
    public static string Current=>typeof(ReleaseManifest).Assembly.GetName().Version!.ToString(3);
    public static int CurrentCode=>Number(Current);
    public static int Number(string version)
    {
        if(!Regex.IsMatch(version,@"\A[1-9][0-9]{0,2}\.(0|[1-9][0-9]?)\.(0|[1-9][0-9]?)\z",RegexOptions.CultureInvariant))
            throw new InvalidDataException();
        var parts=version.Split('.').Select(int.Parse).ToArray();
        return parts[0]*10000+parts[1]*100+parts[2];
    }
    internal static byte[] PublicKey()
    {
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("www/update-key.txt")??throw new InvalidDataException();
        using var reader=new StreamReader(stream);
        return Convert.FromBase64String(reader.ReadToEnd().Trim());
    }
    public static ReleaseManifest Verify(byte[] envelope)=>Verify(envelope,PublicKey());
    internal static ReleaseManifest Verify(byte[] envelope,byte[] publicKey)
    {
        if(envelope.Length is 0 or >Limit)throw new InvalidDataException();
        var options=new JsonDocumentOptions{MaxDepth=4};
        using var outer=JsonDocument.Parse(envelope,options);
        var body=Convert.FromBase64String(outer.RootElement.GetProperty("body").GetString()!);
        var signature=Convert.FromBase64String(outer.RootElement.GetProperty("signature").GetString()!);
        using var verifier=ECDsa.Create();
        verifier.ImportSubjectPublicKeyInfo(publicKey,out var used);
        if(used!=publicKey.Length||verifier.KeySize!=256||signature.Length>80||
           !verifier.VerifyData(body,signature,HashAlgorithmName.SHA256,DSASignatureFormat.Rfc3279DerSequence))
            throw new CryptographicException();
        using var document=JsonDocument.Parse(body,options);
        var data=document.RootElement;
        var version=data.GetProperty("version").GetString()??"";
        int code=Number(version);
        if(data.Num("schema")!=1||data.Num("code")!=code)throw new InvalidDataException();
        return new(version,code,ReleaseFile.Read(data.Get("windows"),210*1024*1024),ReleaseFile.Read(data.Get("android"),64*1024*1024)){
            Setup=data.TryGetProperty("setup",out var installer)?ReleaseFile.Read(installer,210*1024*1024):null
        };
    }
}
internal sealed record ReleaseFile(long Size,string Sha256)
{
    public static ReleaseFile Read(JsonElement payload,long maximum)
    {
        long bytes=payload.Num("size");
        string hash=payload.GetProperty("sha256").GetString()??"";
        if(bytes<1||bytes>maximum||!Regex.IsMatch(hash,@"\A[a-f0-9]{64}\z",RegexOptions.CultureInvariant))
            throw new InvalidDataException();
        return new(bytes,hash);
    }
    public void Verify(Stream input)
    {
        input.Position=0;
        if(input.Length!=Size||!CryptographicOperations.FixedTimeEquals(SHA256.HashData(input),Convert.FromHexString(Sha256)))
            throw new CryptographicException();
        input.Position=0;
    }
}
