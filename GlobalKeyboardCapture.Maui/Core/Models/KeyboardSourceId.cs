namespace GlobalKeyboardCapture.Maui.Core.Models;

internal readonly record struct KeyboardSourceId(KeyboardPlatform Platform, long Window, int? Id, long Connection)
{
    internal static KeyboardSourceId From(KeyEventArgs key) =>
        new(key.Platform, key.WindowId, key.Device?.Id, key.Device?.ConnectionId ?? 0);
}
