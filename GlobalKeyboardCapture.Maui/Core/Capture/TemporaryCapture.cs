using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

// Owned scopes keep temporary requests independent of permanent page handlers.
internal abstract class TemporaryCapture<TResult> : IKeyHandler, IContextualResettableKeyHandler
{
    private readonly TaskCompletionSource<TResult> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object _gate = new();

    protected abstract TResult End(GestureCaptureStatus reason);
    protected abstract void Observe(KeyEventArgs key);
    protected virtual void ConfigureScope(CaptureScope scope) { }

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

    protected virtual bool Affected(KeyboardInputContext context) => false;

    void IContextualResettableKeyHandler.ResetInput(KeyboardInputContext context)
    {
        if (context.Reason is InputResetReason.RouteChanged or InputResetReason.FocusChanged or InputResetReason.DeviceDisconnected)
        {
            lock (_gate)
                if (Affected(context)) Complete(End(GestureCaptureStatus.Interrupted));
            return;
        }
        ResetInput();
    }

    public void ResetInput() => Complete(End(GestureCaptureStatus.Unavailable));

    internal async Task<TResult> RunAsync(IKeyHandlerService service, KeyboardDeviceFilter? filter,
        bool exclusive, TimeSpan timeout, TemporaryCapturePolicy policy, CancellationToken token)
    {
        if (token.IsCancellationRequested) return End(GestureCaptureStatus.Canceled);
        if (!service.IsCapturing) return End(GestureCaptureStatus.Unavailable);
        if (!Enum.IsDefined(policy)) throw new ArgumentOutOfRangeException(nameof(policy));
        using var deadline = new CancellationTokenSource(timeout);
        using var request = (service as KeyHandlerService)?.TemporaryCaptures.Acquire(filter, policy,
            () => Complete(End(GestureCaptureStatus.Canceled)));
        if (service is KeyHandlerService && request is null) return End(GestureCaptureStatus.Busy);
        using var canceled = token.Register(() => Complete(End(GestureCaptureStatus.Canceled)));
        using var expired = deadline.Token.Register(() => Complete(End(GestureCaptureStatus.Timeout)));
        try
        {
            using var lifetime = service is KeyHandlerService owner
                ? owner.InputLifetime(filter?.WindowId ?? 0).Register(ResetInput) : default;
            if (_result.Task.IsCompleted) return await _result.Task.ConfigureAwait(false);
            using var root = filter is null ? service.CreateScope("Temporary", false)
                : service.CreateScope(filter, "Temporary", false);
            if (root is CaptureScope builtIn) ConfigureScope(builtIn);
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
