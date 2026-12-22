using System.Net;

internal static class StudioSession
{
    internal static IEnumerable<HttpListenerContext> Requests(HttpListener server)
    {
        var seconds = int.TryParse(Environment.GetEnvironmentVariable("PLUMBOB_STUDIO_IDLE_SECONDS"), out var configured)
            && configured is > 0 and <= 86400 ? configured : 900;
        Console.WriteLine($"Closes after {seconds} seconds without a connected preview.");
        while (server.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = server.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(seconds)).GetAwaiter().GetResult();
            }
            catch (TimeoutException)
            {
                server.Stop();
                yield break;
            }
            yield return context;
        }
    }
}
