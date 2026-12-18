using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class TemporaryCaptureLease(TemporaryCaptureCoordinator owner, KeyboardDeviceFilter? filter, Action cancel) : IDisposable
{
    internal KeyboardDeviceFilter? Filter { get; } = filter;
    internal Action Cancel { get; } = cancel;
    public void Dispose() => owner.Release(this);
}
