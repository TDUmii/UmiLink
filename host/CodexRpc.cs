using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Threading.Channels;

namespace UmiLink;

internal sealed class CodexRpc : IDisposable
{
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonElement>> _calls = new();
    private readonly SemaphoreSlim _writer = new(1,1);
    private int _next;
    private Process? _process;
    private bool _closed;
    public event Action<string, JsonElement, JsonElement>? Event;
    public event Action? Disconnected;
    public bool Alive => !_closed && _process is { HasExited: false };

    public static string? Find()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var npm = Path.Combine(home, "npm", "node_modules", "@openai");
        var candidates = new List<string>();
        foreach (var parent in new[]{Path.Combine(npm,"codex","node_modules","@openai"), npm})
            foreach (var arch in new[]{"x64","arm64"})
            {
                var vendor = Path.Combine(parent, "codex-win32-" + arch, "vendor", arch == "x64" ? "x86_64-pc-windows-msvc" : "aarch64-pc-windows-msvc");
                candidates.Add(Path.Combine(vendor, "bin", "codex.exe"));
                candidates.Add(Path.Combine(vendor, "codex", "codex.exe"));
            }
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex", "bin", "codex.exe"));
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            if (Path.IsPathFullyQualified(dir) && !dir.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase))
                candidates.Add(Path.Combine(dir,"codex.exe"));
        foreach (var proc in Process.GetProcessesByName("codex"))
        {
            try { if (proc.MainModule?.FileName is string path && path.Contains(@"\WindowsApps\OpenAI.Codex_", StringComparison.OrdinalIgnoreCase)) candidates.Add(path); }
            catch { }
            finally { proc.Dispose(); }
        }
        return candidates.FirstOrDefault(File.Exists);
    }

    public async Task Start(string directory)
    {
        string path = Find() ?? throw new InvalidOperationException("Chưa tìm thấy Codex CLI. Cài Codex trên PC rồi nhấn Thử lại.");
        var info = new ProcessStartInfo(path)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = directory,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false), StandardInputEncoding = new UTF8Encoding(false),
        };
        info.ArgumentList.Add("app-server"); info.ArgumentList.Add("--stdio");
        foreach (var key in info.Environment.Keys.Where(k=>k.StartsWith("CODEX_",StringComparison.OrdinalIgnoreCase)
            && k!="CODEX_HOME" && k!="CODEX_WINDOWS_SANDBOX_PACKAGE_FAMILY").ToArray()) info.Environment.Remove(key);
        _process = Process.Start(info) ?? throw new IOException("Không mở được Codex.");
        _ = _process.StandardError.BaseStream.CopyToAsync(Stream.Null).ContinueWith(_=>{});
        _ = Task.Run(Pump);
        await Request("initialize", new { clientInfo = new { name = "umi_link", title = "Umi Link", version = ReleaseManifest.Current },
            capabilities = new { experimentalApi = true } });
        await Send(new { method = "initialized" });
    }

    private async Task Pump()
    {
        try
        {
            var reader = _process!.StandardOutput;
            while (!_closed && await reader.ReadLineAsync() is string line)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                using var doc = JsonDocument.Parse(line, new JsonDocumentOptions { MaxDepth=192 });
                var root = doc.RootElement;
                var id = root.Get("id");
                var method = root.Str("method");
                if (method.Length > 0)
                {
                    try { Event?.Invoke(method, root.Get("params"), id); }
                    catch { if (id.ValueKind != JsonValueKind.Undefined) _ = Deny(id.Clone()); }
                }
                else if (id.ValueKind == JsonValueKind.Number && id.TryGetInt32(out var n) && _calls.TryRemove(n, out var call))
                {
                    if (root.TryGetProperty("error", out var err)) call.TrySetException(new InvalidOperationException(err.Str("message", 460)));
                    else call.TrySetResult(root.Get("result").Clone());
                }
            }
        }
        catch (Exception) { }
        finally
        {
            foreach (var c in _calls.Values) c.TrySetException(new IOException("Mất kết nối với Codex trên PC."));
            if (!_closed) Disconnected?.Invoke();
        }
    }

    private async Task Send(object payload)
    {
        var json = JsonSerializer.Serialize(payload, Json.Options);
        await _writer.WaitAsync();
        try
        {
            if (!Alive) throw new IOException("Codex chưa sẵn sàng.");
            await _process!.StandardInput.WriteLineAsync(json);
            await _process.StandardInput.FlushAsync();
        }
        finally { _writer.Release(); }
    }
    public Task Reply(JsonElement id, object result) => Send(new { id, result });
    public Task Deny(JsonElement id) => Send(new { id, error=new { code=-32601,message="Client does not support this operation" } });
    public async Task<JsonElement> Request(string method, object payload, int timeout = 45)
    {
        var n = Interlocked.Increment(ref _next);
        var tcs = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        _calls[n] = tcs;
        try
        {
            await Send(new { id=n, method, @params=payload });
            return await tcs.Task.WaitAsync(TimeSpan.FromSeconds(timeout));
        }
        catch (TimeoutException) { throw new TimeoutException("Codex chưa phản hồi. Kiểm tra hội thoại trước khi gửi lại."); }
        finally { _calls.TryRemove(n, out _); }
    }
    public void Dispose()
    {
        _closed=true;
        try { if (_process is { HasExited:false } p) { p.StandardInput.Close(); if (!p.WaitForExit(650)) p.Kill(true); } }
        catch { }
        _process?.Dispose();
    }
}
