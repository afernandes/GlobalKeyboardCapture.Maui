using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui;

internal sealed class GlobalHotkeyRegistrationToken : IDisposable
{
    private WindowsGlobalHotkeyService? _owner;
    private readonly KeyGesture _gesture;
    private readonly long _version;

    public GlobalHotkeyRegistrationToken(
        WindowsGlobalHotkeyService owner,
        KeyGesture gesture,
        long version)
    {
        _owner = owner;
        _gesture = gesture;
        _version = version;
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _owner, null)?.UnregisterHotkey(_gesture, _version);
    }
}
