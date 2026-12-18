using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class SequenceInvocation(KeyboardInputOrigin origin, int remaining)
{
    internal int Remaining = remaining;
    internal bool Matches(Func<KeyEventArgs, bool> matches)
    {
        var key = new KeyEventArgs();
        origin.Restore(key);
        return matches(key);
    }
}
