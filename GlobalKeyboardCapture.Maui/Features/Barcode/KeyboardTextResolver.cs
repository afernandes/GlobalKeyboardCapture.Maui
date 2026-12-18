using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

// Empty native text is an explicit non-printing event. Only null permits fallback.
internal static class KeyboardTextResolver
{
    internal static char? Fallback(KeyEventArgs key) => key.Key == KeyboardKey.Space ? ' ' : key.Character;

    internal static char? First(KeyEventArgs key) => key.Text switch
    {
        null => Fallback(key),
        "" => null,
        var text => text[0]
    };
}
