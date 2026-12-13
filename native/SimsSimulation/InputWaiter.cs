using System.Threading.Channels;

namespace SimsSimulation;

internal sealed class InputWaiter(ChannelReader<string> reader)
{
    private readonly ManualResetEventSlim arrived = new(false, 1);
    private Task<bool>? pending;

    public void Wait(int milliseconds)
    {
        if (pending is null || pending.IsCompleted)
        {
            arrived.Reset();
            pending = reader.WaitToReadAsync().AsTask();
            _ = pending.ContinueWith(static (_, signal) => ((ManualResetEventSlim)signal!).Set(), arrived,
                CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
        if (!pending.IsCompleted) arrived.Wait(milliseconds);
    }
}
