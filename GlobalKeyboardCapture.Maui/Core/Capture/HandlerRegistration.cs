using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed record HandlerRegistration(
    long Id,
    IKeyHandler Handler,
    int Priority,
    CaptureScope? Scope,
    KeyboardDeviceFilter? DeviceFilter)
{
    public volatile bool Active = true;
    public AsyncKeyboardQueue? Queue { get; set; }
}
