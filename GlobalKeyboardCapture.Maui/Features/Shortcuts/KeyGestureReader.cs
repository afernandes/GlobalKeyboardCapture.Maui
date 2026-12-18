using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Interfaces;

namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>Captures a shortcut without permanently registering a handler.</summary>
/// <param name="service">Application capture service.</param>
public sealed class KeyGestureReader(IKeyHandlerService service)
{
    /// <summary>Waits for the next matching key. Exclusive mode requires built-in scopes.</summary>
    public Task<GestureCaptureResult> CaptureAsync(GestureCaptureOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new GestureCaptureOptions();
        return new GestureCaptureSession(options).RunAsync(service, options.Filter, options.Exclusive,
            options.Timeout, options.Concurrency, cancellationToken);
    }
}
