using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Tests.TestDoubles;

internal sealed class BlockingCancellationHandler : IAsyncKeyHandler, IDisposable
{
    public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public ManualResetEventSlim Release { get; } = new();
    public bool ShouldHandle(KeyEventArgs key) => true;

    public async ValueTask HandleKeyAsync(KeyEventArgs key, CancellationToken cancellationToken)
    {
        using var registration = cancellationToken.Register(() =>
        {
            Entered.TrySetResult();
            Release.Wait(TimeSpan.FromSeconds(8));
        });
        Started.TrySetResult();
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
    }

    public void Dispose() => Release.Dispose();
}
