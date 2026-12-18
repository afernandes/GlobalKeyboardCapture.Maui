using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class GestureCaptureSession(GestureCaptureOptions options) : TemporaryCapture<GestureCaptureResult>
{
    internal KeyboardDeviceInfo? Selected { get; init; }

    protected override bool Affected(KeyboardInputContext context) =>
        context.Reason == InputResetReason.DeviceDisconnected && Selected is not null &&
        context.Matches(new KeyEventArgs
        {
            Device = Selected,
            WindowId = options.Filter?.WindowId ?? 0,
            Platform = options.Filter?.Platform ?? default
        });

    protected override GestureCaptureResult End(GestureCaptureStatus reason) => new(reason);

    protected override void Observe(KeyEventArgs key)
    {
        if (Selected is not null && key.Device?.ConnectionId != Selected.ConnectionId)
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
