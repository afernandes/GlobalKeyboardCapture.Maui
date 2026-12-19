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
        if (cancellationToken.IsCancellationRequested)
            return Task.FromResult(new GestureCaptureResult(Core.Execution.GestureCaptureStatus.Canceled));
        options ??= new GestureCaptureOptions();
        if (!Enum.IsDefined(options.ConnectionPolicy)) throw new ArgumentOutOfRangeException(nameof(options));
        var filter = options.Filter;
        var selected = filter?.DeviceId is int id ? (service as Core.Services.KeyHandlerService)?.ConnectedDevice(id) : null;
        if (filter?.DeviceId is not null && options.ConnectionPolicy != Core.Models.KeyboardConnectionPolicy.FollowDeviceId &&
            selected is null)
            return Task.FromResult(new GestureCaptureResult(Core.Execution.GestureCaptureStatus.Interrupted));
        if (options.ConnectionPolicy == Core.Models.KeyboardConnectionPolicy.AllowMatchingDescriptor &&
            !string.IsNullOrWhiteSpace(selected?.Descriptor) && filter is not null &&
            (filter.Descriptor is null || StringComparer.OrdinalIgnoreCase.Equals(filter.Descriptor, selected.Descriptor)))
            filter = new(null, filter.IsVirtual, filter.IsExternal, selected.Descriptor, filter.Platform) { WindowId = filter.WindowId };
        var session = new GestureCaptureSession(options)
        {
            Selected = options.ConnectionPolicy == Core.Models.KeyboardConnectionPolicy.FollowDeviceId ? null : selected,
            Registry = (service as Core.Services.KeyHandlerService)?.DeviceRegistry,
            CanReconnect = selected is not null && filter?.DeviceId is null
        };
        return session.RunAsync(service, filter, options.Exclusive,
            options.Timeout, options.Concurrency, cancellationToken);
    }
}
