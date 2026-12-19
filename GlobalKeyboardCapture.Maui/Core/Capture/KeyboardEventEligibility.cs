using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal static class KeyboardEventEligibility
{
    internal static bool Hotkey(KeyEventArgs key) => key.EventType == KeyboardEventType.KeyDown;
    internal static bool Sequence(KeyEventArgs key) => Hotkey(key) && !key.IsRepeat;
}
