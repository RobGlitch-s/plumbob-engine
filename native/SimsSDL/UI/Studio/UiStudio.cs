using System.Net;
using System.Net.Sockets;

namespace SimsSDL.UI;

internal static class UiStudio
{
    internal static int Run(GameContent content)
    {
        var renderer = new StudioRenderer(content);
        using var stream = typeof(UiStudio).Assembly.GetManifestResourceStream("SimsSDL.UI.Studio.index.html")
            ?? throw new ContentError("UI Studio is missing from this build.");
        using var reader = new StreamReader(stream);
        byte[] page = Encoding.UTF8.GetBytes(reader.ReadToEnd());
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var examples = JsonSerializer.SerializeToUtf8Bytes(renderer.Examples(), json);
        using var server = new HttpListener();
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        string origin = $"http://{probe.LocalEndpoint}";
        string path = $"/{Guid.NewGuid():N}/";
        probe.Stop();
        server.Prefixes.Add(origin + path);
        server.Start();
        Console.WriteLine($"Plumbob Engine UI Studio    {origin}{path}");
        Console.WriteLine("Press Ctrl+C to close the studio.");
        if (Environment.GetEnvironmentVariable("PLUMBOB_OPEN_STUDIO") == "1")
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(origin + path) { UseShellExecute = true });

        foreach (var context in StudioSession.Requests(server))
        {
            var req = context.Request;
            using var res = context.Response;
            res.Headers["Cache-Control"] = "no-store";
            res.Headers["Referrer-Policy"] = "no-referrer";
            res.Headers["Content-Security-Policy"] = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data: blob:; connect-src 'self'; frame-ancestors 'none'";
            void Send(byte[] bytes, string mime = "application/json", int status = 200)
            {
                res.StatusCode = status;
                res.ContentType = mime;
                res.ContentLength64 = bytes.Length;
                res.OutputStream.Write(bytes);
            }

            try
            {
                if (req.HttpMethod == "GET" && req.RawUrl == path + "alive")
                    Send([], "text/plain", 204);
                else if (req.HttpMethod == "GET" && req.RawUrl == path)
                    Send(page, "text/html; charset=utf-8");
                else if (req.HttpMethod == "GET" && req.RawUrl == path + "examples")
                    Send(examples);
                else if (req.HttpMethod == "POST" && req.RawUrl == path + "render"
                    && req.Headers["Origin"] == origin && req.ContentType == "application/json"
                    && req.ContentLength64 is > 0 and <= 262144)
                {
                    var request = JsonSerializer.Deserialize<StudioRenderer.Request>(req.InputStream, json)
                        ?? throw new ContentError("Supply a window definition.");
                    Send(JsonSerializer.SerializeToUtf8Bytes(renderer.Render(request), json));
                }
                else Send([], "text/plain", 404);
            }
            catch (Exception ex) when (ex is IOException or HttpListenerException) { }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                try { Send(JsonSerializer.SerializeToUtf8Bytes(new { error = ex.Message }), status: 400); }
                catch (Exception disconnected) when (disconnected is IOException or HttpListenerException) { }
            }
        }
        return 0;
    }
}
