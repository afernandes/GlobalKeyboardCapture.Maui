using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class HotkeyRegistrationToken : IDisposable
{
    private HotkeyHandler? _owner;
    private readonly KeyGesture _gesture;
    private readonly long _registrationId;

    public HotkeyRegistrationToken(HotkeyHandler owner, KeyGesture gesture, long registrationId)
    {
        _owner = owner;
        _gesture = gesture;
        _registrationId = registrationId;
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _owner, null)?.UnregisterHotkey(_gesture, _registrationId);
    }
}
