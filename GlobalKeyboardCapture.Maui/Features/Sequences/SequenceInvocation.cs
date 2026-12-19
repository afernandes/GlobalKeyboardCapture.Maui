using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class SequenceInvocation(SequenceRegistration item, KeyboardInputOrigin origin, CancellationToken lifetime)
{
    internal SequenceRegistration Registration { get; } = item;
    internal CancellationToken Lifetime { get; } = lifetime;
    internal KeyboardInputOrigin Origin { get; } = origin;

    internal bool Matches(Func<KeyEventArgs, bool> matches)
    {
        var key = new KeyEventArgs();
        Origin.Restore(key);
        return matches(key);
    }
}
