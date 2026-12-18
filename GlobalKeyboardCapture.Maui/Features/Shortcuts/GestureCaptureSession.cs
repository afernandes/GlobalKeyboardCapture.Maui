using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class GestureCaptureSession(GestureCaptureOptions options) : TemporaryCapture<GestureCaptureResult>
{
    protected override GestureCaptureResult End(GestureCaptureStatus reason) => new(reason);

    protected override void Observe(KeyEventArgs key)
    {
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
