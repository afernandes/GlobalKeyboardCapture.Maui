using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class GestureCaptureSession(GestureCaptureOptions options) : TemporaryCapture<GestureCaptureResult>
{
    internal KeyboardDeviceInfo? Selected { get; init; }

    internal IKeyboardDeviceService? Registry { get; init; }
    internal bool CanReconnect { get; init; }
    private volatile bool _disconnected;

    protected override void ConfigureScope(CaptureScope scope)
    {
        if (CanReconnect)
            scope.ConnectionMatches = key => _disconnected || key.Device?.Id == Selected!.Id;
    }

    protected override bool Affected(KeyboardInputContext context)
    {
        if (context.Reason != InputResetReason.DeviceDisconnected || Selected is null ||
            !context.Matches(new KeyEventArgs
            {
                Device = Selected,
                WindowId = options.Filter?.WindowId ?? 0,
                Platform = options.Filter?.Platform ?? default
            })) return false;
        if (!CanReconnect) return true;
        _disconnected = true;
        return false;
    }

    protected override GestureCaptureResult End(GestureCaptureStatus reason) => new(reason);

    protected override void Observe(KeyEventArgs key)
    {
        if (_disconnected)
        {
            KeyboardDeviceInfo? match = null;
            foreach (var device in Registry!.Devices)
            {
                if (!StringComparer.OrdinalIgnoreCase.Equals(device.Descriptor, Selected!.Descriptor)) continue;
                if (match is not null)
                {
                    Complete(End(GestureCaptureStatus.AmbiguousDevice));
                    return;
                }
                match = device;
            }
            if (match is null || key.Device?.Id != match.Id || key.Device.ConnectionId != match.ConnectionId) return;
        }
        else if (Selected is not null && key.Device?.ConnectionId != Selected.ConnectionId)
        {
            Complete(End(GestureCaptureStatus.Interrupted));
            return;
        }
        if (key.FocusKind == KeyboardFocusKind.Password) return;
        if (key.Key == KeyboardKey.None && key.Modifiers != KeyModifiers.None && options.IgnoreModifierOnly) return;
        if (options.Exclusive) key.Handled = true;
        if (options.CancelOnEscape && key.Key == KeyboardKey.Escape && key.Modifiers == KeyModifiers.None)
            Complete(End(GestureCaptureStatus.Canceled));
        else if (KeyGesture.TryFromEvent(key, out var gesture))
            Complete(new GestureCaptureResult(GestureCaptureStatus.Success, gesture, key.Location));
        else Complete(End(GestureCaptureStatus.InvalidGesture));
    }
}
