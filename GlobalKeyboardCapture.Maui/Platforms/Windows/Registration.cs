using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui;

internal sealed class Registration(
    int nativeId,
    long version,
    KeyGesture gesture,
    Action action,
    uint nativeModifiers,
    uint virtualKey)
{
    public int NativeId { get; } = nativeId;
    public long Version { get; set; } = version;
    public KeyGesture Gesture { get; } = gesture;
    public Action Action { get; set; } = action;
    public uint NativeModifiers { get; set; } = nativeModifiers;
    public uint VirtualKey { get; set; } = virtualKey;
}
