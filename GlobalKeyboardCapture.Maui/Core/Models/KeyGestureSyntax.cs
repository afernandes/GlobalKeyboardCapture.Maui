namespace GlobalKeyboardCapture.Maui.Core.Models;

internal static class KeyGestureSyntax
{
    private static readonly Dictionary<string, KeyModifiers> ModifierNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Ctrl"] = KeyModifiers.Control,
        ["Control"] = KeyModifiers.Control,
        ["Alt"] = KeyModifiers.Alt,
        ["Shift"] = KeyModifiers.Shift,
        ["Win"] = KeyModifiers.Meta,
        ["Windows"] = KeyModifiers.Meta,
        ["Meta"] = KeyModifiers.Meta,
        ["Command"] = KeyModifiers.Meta,
        ["Cmd"] = KeyModifiers.Meta
    };

    private static readonly Dictionary<string, KeyboardKey> NamedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Enter"] = KeyboardKey.Enter,
        ["Return"] = KeyboardKey.Enter,
        ["Tab"] = KeyboardKey.Tab,
        ["Backspace"] = KeyboardKey.Backspace,
        ["Delete"] = KeyboardKey.Delete,
        ["Del"] = KeyboardKey.Delete,
        ["Escape"] = KeyboardKey.Escape,
        ["Esc"] = KeyboardKey.Escape,
        ["Space"] = KeyboardKey.Space,
        ["Spacebar"] = KeyboardKey.Space,
        ["Insert"] = KeyboardKey.Insert,
        ["Ins"] = KeyboardKey.Insert,
        ["Up"] = KeyboardKey.Up,
        ["ArrowUp"] = KeyboardKey.Up,
        ["Down"] = KeyboardKey.Down,
        ["ArrowDown"] = KeyboardKey.Down,
        ["Left"] = KeyboardKey.Left,
        ["ArrowLeft"] = KeyboardKey.Left,
        ["Right"] = KeyboardKey.Right,
        ["ArrowRight"] = KeyboardKey.Right,
        ["Home"] = KeyboardKey.Home,
        ["End"] = KeyboardKey.End,
        ["PageUp"] = KeyboardKey.PageUp,
        ["PgUp"] = KeyboardKey.PageUp,
        ["PageDown"] = KeyboardKey.PageDown,
        ["PgDn"] = KeyboardKey.PageDown,
        ["CapsLock"] = KeyboardKey.CapsLock,
        ["NumLock"] = KeyboardKey.NumLock,
        ["ScrollLock"] = KeyboardKey.ScrollLock,
        ["PrintScreen"] = KeyboardKey.PrintScreen,
        ["PrtSc"] = KeyboardKey.PrintScreen,
        ["PauseBreak"] = KeyboardKey.PauseBreak,
        ["Pause"] = KeyboardKey.PauseBreak,
        ["Menu"] = KeyboardKey.Menu,
        ["VolumeUp"] = KeyboardKey.VolumeUp,
        ["VolumeDown"] = KeyboardKey.VolumeDown,
        ["VolumeMute"] = KeyboardKey.VolumeMute,
        ["Mute"] = KeyboardKey.VolumeMute,
        ["Back"] = KeyboardKey.Back,
        ["Forward"] = KeyboardKey.Forward,
        ["Search"] = KeyboardKey.Search,
        ["MediaPlayPause"] = KeyboardKey.MediaPlayPause,
        ["MediaStop"] = KeyboardKey.MediaStop,
        ["MediaNext"] = KeyboardKey.MediaNext,
        ["MediaPrevious"] = KeyboardKey.MediaPrevious
    };

    internal static bool TryParse(string? value, out KeyboardKey mainKey, out char? character, out KeyModifiers modifiers)
    {
        mainKey = KeyboardKey.None;
        character = null;
        modifiers = KeyModifiers.None;
        if (value is null || value.Length == 0)
            return false;

        // Preserve a literal final Unicode separator, even after a modifier.
        var separator = value[value.Length - 1] != ' ' && char.IsWhiteSpace(value[value.Length - 1]) && !char.IsControl(value[value.Length - 1])
            && (value.Length == 1 || value[value.Length - 2] == '+');
        var text = separator ? value : value.Trim();
        if (text.Length == 1 && (separator || text[0] == '+'))
        {
            character = text[0];
            return true;
        }

        var literal = separator || text.EndsWith("++", StringComparison.Ordinal);
        var tokenText = literal ? text.Substring(0, text.Length - 2) : text;
        var tokens = tokenText.Split('+');
        if (tokens.Length == 0 || tokens.Any(string.IsNullOrEmpty))
            return false;

        character = literal ? text[text.Length - 1] : null;

        foreach (var part in tokens)
        {
            var token = part.Trim();
            if (token.Length == 0) return false;
            if (ModifierNames.TryGetValue(token, out var modifier))
            {
                modifiers |= modifier;
                continue;
            }

            if (mainKey != KeyboardKey.None || character.HasValue)
                return false;

            if (!TryParseMainKey(token, out mainKey, out character))
                return false;
        }

        if (mainKey == KeyboardKey.None && !character.HasValue)
            return false;

        if (character.HasValue) character = char.ToUpperInvariant(character.Value);
        return true;
    }

    private static bool TryParseMainKey(string token, out KeyboardKey key, out char? character)
    {
        character = null;
        if (NamedKeys.TryGetValue(token, out key))
            return true;
        if (TryParseFunctionKey(token, out key))
            return true;
        if (token.Equals("Plus", StringComparison.OrdinalIgnoreCase)
            || token.Equals("OemPlus", StringComparison.OrdinalIgnoreCase)
            || token.Equals("Add", StringComparison.OrdinalIgnoreCase))
        {
            key = KeyboardKey.Character;
            character = '+';
            return true;
        }
        if (token.Equals("Minus", StringComparison.OrdinalIgnoreCase)
            || token.Equals("OemMinus", StringComparison.OrdinalIgnoreCase))
        {
            key = KeyboardKey.Character;
            character = '-';
            return true;
        }
        if (token.Length == 1 && !char.IsControl(token[0]) && !char.IsSurrogate(token[0]))
        {
            key = KeyboardKey.Character;
            character = token[0];
            return true;
        }

        key = KeyboardKey.None;
        return false;
    }

#if NETSTANDARD2_0
    internal static bool TryParseFunctionKey(string token, out KeyboardKey key)
    {
        key = KeyboardKey.None;
        if (token.Length is not (2 or 3) || (token[0] != 'F' && token[0] != 'f'))
            return false;
        if (!int.TryParse(token.Substring(1), out var number) || number is < 1 or > 24)
            return false;

        key = (KeyboardKey)((int)KeyboardKey.F1 + number - 1);
        return true;
    }

#else
    private static bool TryParseFunctionKey(string token, out KeyboardKey key) =>
        KeyGesture.TryParseFunctionKey(token, out key);
#endif
}
