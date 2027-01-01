using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;

namespace UmiLink;

internal static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { MaxDepth = 84 };
    public static byte[] Bytes(object value) => JsonSerializer.SerializeToUtf8Bytes(value, Options);
    public static string Str(this JsonElement el, string name, int max = 10000)
        => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var prop)
           && prop.ValueKind == JsonValueKind.String ? Limit(prop.GetString(), max) : "";
    public static JsonElement Get(this JsonElement el, string name)
        => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var prop) ? prop : default;
    public static bool Is(this JsonElement el, string name) => el.Get(name).ValueKind == JsonValueKind.True;
    public static long Num(this JsonElement el, string name)
        => el.Get(name).ValueKind == JsonValueKind.Number && el.Get(name).TryGetInt64(out var n) ? n : 0;
    public static IEnumerable<JsonElement> Values(this JsonElement el, string name)
        => el.Get(name).ValueKind == JsonValueKind.Array ? el.Get(name).EnumerateArray() : [];
    public static string Limit(string? value, int len)
    {
        if (value is null || len<=0) return "";
        if (value.Length <= len) return value;
        return value[..(char.IsHighSurrogate(value[len-1]) ? len-1 : len)];
    }
    public static string SafeName(string name) => Limit(Regex.Replace(name, @"[\p{Cc}\p{Cf}<>]", "").Trim(), 44);
    public static string Id() => Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
    public static string Fingerprint(X509Certificate cert) => Convert.ToHexString(SHA256.HashData(cert.GetRawCertData()));
    public static string CheckCode(string pc, string phone)
        => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes($"UmiLink/1|{pc}|{phone}")))[..8];
    public static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    public static string ShortError(Exception e)
    {
        var msg = Regex.Replace(e.GetBaseException().Message, @"(?i)(bearer\s+[^\s""']+|(?:sk[-_]|agt_)[a-z0-9_-]{10,})", "[ẩn]");
        return Limit(msg, 360);
    }
}

internal record Folder(string Id, string Name, string Path, bool Write);
internal record Trust(string Kid, string Name, long Added,bool Internet=false,bool Power=false,string Rendezvous="",string PowerKey="",string InternetKey="",bool Provisioned=false,bool DesktopChat=false,int Held=0,bool Audio=false,bool Screenshot=false);
internal record Prefs
{
    public string Name { get; init; } = Environment.MachineName;
    public bool Lan { get; init; } = true;
    public bool Usb { get; init; } = true;
    public bool Paused { get; init; }
    public bool Internet { get; init; }
    public string FixedHost { get; init; } = "";
    public bool Locate { get; init; } = true;
    public bool Minimize { get; init; } = true;
    public bool CheckUpdates { get; init; } = true;
    public int SkippedVersion { get; init; }
    public long LastUpdateCheck { get; init; }
    public bool DesktopQuestions { get; init; }=true;
    public bool DesktopFirst { get; init; }
    public bool ShareQuota { get; init; } = true;
    public DeskDesign MonitorDesign { get; init; } = DeskDesign.Default;
    public bool ShareMonitor { get; init; } = true;
    public bool ShareNowPlaying { get; init; } = true;
    public bool Library { get; init; }
    public Folder[] Folders { get; init; } = [];
    public Trust[] Paired { get; init; } = [];
    public string[] Own { get; init; } = [];
}

internal sealed class Storage : IDisposable
{
    private readonly object _lock = new();
    public readonly string Dir;
    public readonly X509Certificate2 Cert;
    public readonly string Key;
    private volatile Prefs _prefs;
    public Prefs Current => _prefs;
    public Storage(string dir)
    {
        Dir = dir;
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "prefs.dat");
        if (File.Exists(file)){
            var bytes=Load(file);
            try{
                var saved=JsonSerializer.Deserialize<Prefs>(bytes,Json.Options)??throw new IOException("Không đọc được cài đặt.");
                // Bits 2 and 64 belonged to controls that no longer exist.
                // Keep all other grants, including suspended ones, byte-for-byte.
                _prefs=saved with{Paired=saved.Paired.Select(d=>d with{Held=d.Held&~66}).ToArray()};
            }finally{CryptographicOperations.ZeroMemory(bytes);}
        }
        else
        {
            string workspace = Path.Combine(dir, "Workspace");
            Directory.CreateDirectory(workspace);
            _prefs = new Prefs { Folders = [new Folder(Json.Id(), "Không gian riêng", workspace, false)] };
            Change(p => p);
        }
        var pfx = Path.Combine(dir, "identity.dat");
        if (!File.Exists(pfx))
        {
            using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var req = new CertificateRequest("CN=Umi Link", ec, HashAlgorithmName.SHA256);
            req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
            req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
            req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, false));
            using var cert = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(10));
            Save(pfx, cert.Export(X509ContentType.Pfx));
        }
        var data = Load(pfx);
        try { Cert = X509CertificateLoader.LoadPkcs12(data, (string?)null, X509KeyStorageFlags.UserKeySet); }
        finally { CryptographicOperations.ZeroMemory(data); }
        Key = Json.Fingerprint(Cert);
    }
    internal static byte[] Load(string path) => ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
    internal static void Save(string path, byte[] data)
    {
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser));
        File.Move(temp, path, true);
    }
    public void Change(Func<Prefs, Prefs> update)
    {
        lock (_lock)
        {
            var value = update(_prefs);
            Save(Path.Combine(Dir, "prefs.dat"), Json.Bytes(value));
            _prefs = value;
        }
    }
    public void Dispose() => Cert.Dispose();
}
