using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace UmiLink;

// Locator material is kept in DPAPI-protected preferences and provisioned only
// inside a locally paired connection. It never enters PC or Android WebViews.
internal static class RouteDirectory
{
    private static readonly HttpClient Http=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})
        {Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=65536};
    internal static string Create()=>Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant()+":"+
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    internal static bool Valid(string value)=>Regex.IsMatch(value,@"\A[a-f0-9]{48}:[a-zA-Z0-9+/]{43}=\z");
    internal static string Domain(string host)
    {
        host=host.Trim().ToLowerInvariant();
        if(host.Length is <4 or >253||IPAddress.TryParse(host,out _)||
            !Regex.IsMatch(host,@"\A(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}\z",RegexOptions.CultureInvariant)||
            host.EndsWith(".localhost")||host.EndsWith(".local")||host.EndsWith(".internal")||host.EndsWith(".invalid"))
            throw new InvalidOperationException("Nhập tên miền Internet, không kèm đường dẫn hoặc cổng.");
        return host;
    }
    internal static string Seal(string locator,string serverPin,string clientPin,string hostname,long issued)
    {
        if(!Valid(locator))throw new ArgumentException("Invalid profile");
        var secret=Convert.FromBase64String(locator[49..]);
        try{
            var clear=Json.Bytes(new {v=1,domain=Domain(hostname),issued,expires=issued+21600000});
            var output=new byte[12+clear.Length+16];
            RandomNumberGenerator.Fill(output.AsSpan(0,12));
            using var aes=new AesGcm(secret,16);
            aes.Encrypt(output.AsSpan(0,12),clear,output.AsSpan(12,clear.Length),output.AsSpan(12+clear.Length,16),
                Encoding.ASCII.GetBytes("UmiLink/route/1|"+serverPin+"|"+clientPin));
            return Convert.ToBase64String(output);
        }finally{CryptographicOperations.ZeroMemory(secret);}
    }
    internal static async Task<bool> Publish(string locator,string serverPin,string clientPin,string hostname,CancellationToken stop)
    {
        try{
            var message=Seal(locator,serverPin,clientPin,hostname,Json.Now);
            using var request=new HttpRequestMessage(HttpMethod.Post,"https://ntfy.sh/umi-"+locator[..48]);
            request.Headers.Add("X-Firebase","no");
            request.Headers.Add("X-Priority","1");
            request.Headers.UserAgent.ParseAdd("UmiLink/1.4");
            request.Content=new StringContent(message,Encoding.ASCII,"text/plain");
            using var response=await Http.SendAsync(request,stop);
            if(!response.IsSuccessStatusCode)return false;
            using var reply=JsonDocument.Parse(await response.Content.ReadAsStringAsync(stop));
            return reply.RootElement.Str("message",2048)==message;
        }
        catch(Exception e) when(e is HttpRequestException or TaskCanceledException or JsonException or IOException){return false;}
    }
}
