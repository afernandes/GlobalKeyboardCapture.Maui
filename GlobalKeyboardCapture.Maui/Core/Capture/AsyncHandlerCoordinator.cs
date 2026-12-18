using GlobalKeyboardCapture.Maui.Core.Execution;

namespace GlobalKeyboardCapture.Maui.Core.Services;

// Track before releasing the registration lock. Cancellation and callbacks run outside that lock.
internal sealed class AsyncHandlerCoordinator
{
    private readonly HashSet<Task> _retiring = [];

    internal void Track(AsyncKeyboardQueue queue)
    {
        lock (_retiring) _retiring.Add(queue.Completion);
    }

    internal void Stop(AsyncKeyboardQueue queue)
    {
        queue.Stop();
        _ = queue.Completion.ContinueWith(completed =>
        {
            lock (_retiring) _retiring.Remove(completed);
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    internal Task DrainAsync()
    {
        lock (_retiring) return Task.WhenAll(_retiring);
    }
}
