using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Tests.TestDoubles;

internal sealed class EphemeralPlatform : IPlatformKeyHandler
{
    public bool SupportsMultiplePlatformViews => false;
    private object? _view;
    public void Attach(object platformView) => _view = platformView;
    public bool Detach(object platformView) => ReferenceEquals(Interlocked.CompareExchange(ref _view, null, platformView), platformView);
    public void ConfigureHandler(Action<KeyEventArgs> onKeyPressed) => ArgumentNullException.ThrowIfNull(onKeyPressed);
    public void Cleanup() => _view = null;
}
