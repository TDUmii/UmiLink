using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Threading.Channels;

namespace UmiLink;

internal sealed class CodexRpc : IDisposable,IAsyncDisposable
{
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonElement>> _calls = new();
    private readonly SemaphoreSlim _writer = new(1,1);
    private int _next;
    private Process? _process;
    private volatile bool _closed;
    public event Action<string, JsonElement, JsonElement>? Event;
    public event Action? Disconnected;
    public bool Alive => !_closed && _process is { HasExited: false };

    public bool Desktop {get; private set;}
    private volatile Process? initialized;

    public async Task Start(string directory)
    {
        var options=CodexInstall.Locate().Take(4).ToArray();
        if(options.Length==0)throw new InvalidOperationException("Chưa tìm thấy Codex trên Windows. Mở mục Codex trong ChatGPT, sau đó bấm Kết nối lại.");
        foreach(var option in options){
            if(_closed)throw new ObjectDisposedException(nameof(CodexRpc));
            try{
                await Launch(directory,option.Path);
                Desktop=option.Desktop;
                initialized=_process;
                if(!Alive)throw new IOException();
                return;
            }
            catch(Exception){
                initialized=null;
                var failed=Interlocked.Exchange(ref _process,null);
                if(failed!=null)Stop(failed);
            }
        }
        throw new InvalidOperationException("Đã tìm thấy Codex nhưng chưa thể khởi động. Mở Codex trong ChatGPT, cập nhật ứng dụng rồi bấm Kết nối lại.");
    }
    private async Task Launch(string directory,string path)
    {
        var info = new ProcessStartInfo(path)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = directory,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false), StandardInputEncoding = new UTF8Encoding(false),
        };
        info.ArgumentList.Add("app-server"); // Standard input/output is the default across Desktop versions.
        foreach (var key in info.Environment.Keys.Where(k=>k.StartsWith("CODEX_",StringComparison.OrdinalIgnoreCase)
            && k!="CODEX_HOME" && k!="CODEX_WINDOWS_SANDBOX_PACKAGE_FAMILY").ToArray()) info.Environment.Remove(key);
        var launched = _process = Process.Start(info) ?? throw new IOException("Không mở được Codex.");
        // Process redirection uses synchronous anonymous pipes on Windows.
        // Blocking a pool worker per stream starves the phone writer, pings
        // and other chats when several Codex sessions start together.
        _=Task.Factory.StartNew(()=>DrainErrors(launched),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        _=Task.Factory.StartNew(()=>Pump(launched),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        await Request("initialize", new { clientInfo = new { name = "umi_link", title = "Umi Link", version = ReleaseManifest.Current },
            capabilities = new { experimentalApi = true } },15);
        await Send(new { method = "initialized" });
    }

    private static void DrainErrors(Process process)
    {
        try{process.StandardError.BaseStream.CopyTo(Stream.Null,4096);}
        catch(Exception e)when(e is IOException or InvalidOperationException){/* Process exited during startup or shutdown. */}
    }
    private void Pump(Process process)
    {
        try
        {
            var reader = process.StandardOutput;
            while (!_closed && reader.ReadLine() is string line)
            {
                if(!ReferenceEquals(process,_process))break;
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
            if(ReferenceEquals(process,_process)){
                foreach (var c in _calls.Values) c.TrySetException(new IOException("Mất kết nối với Codex trên PC."));
                if(!_closed&&ReferenceEquals(process,initialized))Disconnected?.Invoke();
            }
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
    private static void Stop(Process p)
    {
        try { if (!p.HasExited) { p.StandardInput.Close(); if (!p.WaitForExit(650)) {p.Kill(true);p.WaitForExit(1500);} } }
        catch { }
        p.Dispose();
    }
    private Process? Detach()
    {
        _closed=true;
        var process=Interlocked.Exchange(ref _process,null);
        foreach(var c in _calls.Values)c.TrySetCanceled();
        return process;
    }
    public void Dispose(){if(Detach() is {} process)Stop(process);}
    public async ValueTask DisposeAsync()
    {
        // A batch of timers may finish together. Do not tie up the workers
        // that deliver the remaining inputs while child processes exit.
        using var process=Detach();
        if(process==null)return;
        try{
            if(process.HasExited)return;
            process.StandardInput.Close();
            using var timeout=new CancellationTokenSource(650);
            try{await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);}
            catch(OperationCanceledException){
                if(!process.HasExited){
                    process.Kill(true);
                    using var killed=new CancellationTokenSource(1500);
                    await process.WaitForExitAsync(killed.Token).ConfigureAwait(false);
                }
            }
        }catch(Exception){/* Same best-effort shutdown as the synchronous path. */}
    }
}
