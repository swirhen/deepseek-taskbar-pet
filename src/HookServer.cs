using System.Net;
using System.Text.Json;

namespace DeepSeekTaskbarPet;

/// <summary>Codex のフック（curl.exe）と DeepSeek Harness のプラグインから届く JSON を、この PC の中だけで受け取る。</summary>
public sealed class HookServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly Action<HookEvent> _onEvent;

    public HookServer(int port, Action<HookEvent> onEvent)
    {
        _onEvent = onEvent;
        _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        _listener.Start();
        _ = Task.Run(LoopAsync);
    }

    private async Task LoopAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try { context = await _listener.GetContextAsync(); }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) { return; }
            _ = HandleAsync(context);
        }
    }

    private async Task HandleAsync(HttpListenerContext context)
    {
        HookEvent? hook = null;
        var status = 204;
        try
        {
            var request = context.Request;
            // Origin が付くのはブラウザのページからの要求なので受け付けない
            if (request.HttpMethod != "POST" || request.Url?.AbsolutePath != "/hook" || request.Headers["Origin"] != null)
            {
                status = 403;
            }
            else
            {
                using var json = await JsonDocument.ParseAsync(request.InputStream);
                hook = HookEvent.Parse(json.RootElement);
                if (hook == null) status = 400;
            }
        }
        catch (JsonException) { status = 400; }
        catch (Exception e) when (e is HttpListenerException or System.IO.IOException) { return; }

        if (hook != null) _onEvent(hook);
        try
        {
            context.Response.StatusCode = status;
            context.Response.Close();
        }
        catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException) { }
    }

    public void Dispose() => _listener.Close();
}
