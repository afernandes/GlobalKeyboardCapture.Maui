using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Tests.TestDoubles;

internal sealed class RetiringHandler : IAsyncKeyHandler
{
    internal TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal TaskCompletionSource Canceling { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool ShouldHandle(KeyEventArgs key) => true;

    public async ValueTask HandleKeyAsync(KeyEventArgs key, CancellationToken cancellationToken)
    {
        using var subscription = cancellationToken.Register(() =>
        {
            Canceling.TrySetResult();
            Release.Task.Wait(TimeSpan.FromSeconds(10));
        });
        Started.SetResult();
        await Release.Task;
    }
}
