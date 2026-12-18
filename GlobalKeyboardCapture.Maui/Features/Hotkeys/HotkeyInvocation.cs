using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

// Do not retain the native event or its text while waiting for UI dispatch.
internal sealed class HotkeyInvocation(KeyEventArgs key)
{
    private readonly KeyboardInputOrigin _origin = KeyboardInputOrigin.From(key);
    internal CancellationToken Lifetime { get; } = key.InputLifetime;
    internal bool Matches(KeyboardInputContext context)
    {
        var source = new KeyEventArgs();
        _origin.Restore(source);
        return context.Matches(source);
    }
}
