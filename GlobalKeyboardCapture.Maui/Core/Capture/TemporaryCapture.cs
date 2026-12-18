using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

// Owned scopes keep temporary requests independent of permanent page handlers.
internal abstract class TemporaryCapture<TResult> : IKeyHandler, IResettableKeyHandler
{
    private readonly TaskCompletionSource<TResult> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object _gate = new();

    protected abstract TResult End(GestureCaptureStatus reason);
    protected abstract void Observe(KeyEventArgs key);

    protected void Complete(TResult result) => _result.TrySetResult(result);

    public bool ShouldHandle(KeyEventArgs key) => !_result.Task.IsCompleted &&
        key.EventType == KeyboardEventType.KeyDown && !key.IsRepeat;

    public void HandleKey(KeyEventArgs key)
    {
        lock (_gate)
        {
            if (!ShouldHandle(key)) return;
            Observe(key);
        }
    }

    public void ResetInput() => Complete(End(GestureCaptureStatus.Unavailable));

    internal async Task<TResult> RunAsync(IKeyHandlerService service, KeyboardDeviceFilter? filter,
        bool exclusive, TimeSpan timeout, CancellationToken token)
    {
        if (token.IsCancellationRequested) return End(GestureCaptureStatus.Canceled);
        if (!service.IsCapturing) return End(GestureCaptureStatus.Unavailable);
        using var deadline = new CancellationTokenSource(timeout);
        using var canceled = token.Register(() => Complete(End(GestureCaptureStatus.Canceled)));
        using var expired = deadline.Token.Register(() => Complete(End(GestureCaptureStatus.Timeout)));
        try
        {
            using var lifetime = service is KeyHandlerService owner
                ? owner.InputLifetime(filter?.WindowId ?? 0).Register(ResetInput) : default;
            if (_result.Task.IsCompleted) return await _result.Task.ConfigureAwait(false);
            using var root = filter is null ? service.CreateScope("Temporary", false)
                : service.CreateScope(filter, "Temporary", false);
            var scope = exclusive ? root.CreateChildScope("Capture", CaptureScopeMode.Exclusive) : root;
            using var registration = scope.RegisterHandler(this, int.MaxValue);
            if (!service.IsCapturing) ResetInput();
            if (!_result.Task.IsCompleted) root.IsEnabled = true;
            return await _result.Task.ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            return End(GestureCaptureStatus.Unavailable);
        }
    }
}
