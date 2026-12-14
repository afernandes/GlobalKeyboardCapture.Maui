using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal readonly record struct KeyboardInputOrigin(
    KeyboardPlatform Platform, long Window, KeyboardDeviceInfo? Device, KeyboardFocusKind Focus)
{
    internal static KeyboardInputOrigin From(KeyEventArgs key) =>
        new(key.Platform, key.WindowId, key.Device, key.FocusKind);

    internal void Restore(KeyEventArgs key)
    {
        key.Platform = Platform;
        key.WindowId = Window;
        key.Device = Device;
        key.FocusKind = Focus;
    }
}
