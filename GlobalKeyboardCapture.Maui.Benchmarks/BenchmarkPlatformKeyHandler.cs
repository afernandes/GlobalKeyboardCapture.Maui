using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Benchmarks;

internal sealed class BenchmarkPlatformKeyHandler : IPlatformKeyHandler
{
    private Action<KeyEventArgs>? _callback;

    public bool SupportsMultiplePlatformViews => true;

    public void Attach(object platformView)
    {
    }

    public bool Detach(object platformView) => true;

    public void ConfigureHandler(Action<KeyEventArgs> onKeyPressed) => _callback = onKeyPressed;

    public void Cleanup()
    {
    }

    public void Dispatch(KeyEventArgs key) => _callback!(key);
}
