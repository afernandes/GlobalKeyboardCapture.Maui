using System.Text;

namespace GlobalKeyboardCapture.Maui.Core.Models;

/// <summary>
/// A normalized, platform-neutral key and modifier combination.
/// </summary>
public readonly record struct KeyGesture
{
    private const int INITIAL_STRING_CAPACITY = 32;

    /// <summary>Gets the platform-neutral logical key.</summary>
    public KeyboardKey Key { get; }

    /// <summary>Gets the printable character when <see cref="Key"/> is <see cref="KeyboardKey.Character"/>.</summary>
    public char? Character { get; }

    /// <summary>Gets the required modifier flags.</summary>
    public KeyModifiers Modifiers { get; }

    /// <summary>Creates a printable-character gesture.</summary>
    /// <param name="character">The printable character.</param>
    /// <param name="modifiers">The required modifiers.</param>
    public KeyGesture(char character, KeyModifiers modifiers = KeyModifiers.None)
    {
        ValidateModifiers(modifiers);
        if (char.IsControl(character) || char.IsSurrogate(character))
            throw new ArgumentOutOfRangeException(nameof(character), "A gesture character cannot be a control character.");

        if (character == ' ')
        {
            Key = KeyboardKey.Space;
            Character = null;
        }
        else
        {
            Key = KeyboardKey.Character;
            Character = char.ToUpperInvariant(character);
        }

        Modifiers = modifiers;
    }

    /// <summary>Creates a named-key gesture.</summary>
    /// <param name="key">A named logical key other than <see cref="KeyboardKey.None"/> or <see cref="KeyboardKey.Character"/>.</param>
    /// <param name="modifiers">The required modifiers.</param>
    public KeyGesture(KeyboardKey key, KeyModifiers modifiers = KeyModifiers.None)
    {
        ValidateModifiers(modifiers);
        if (!Enum.IsDefined(key) || key is KeyboardKey.None or KeyboardKey.Character)
            throw new ArgumentOutOfRangeException(nameof(key), "Use the character constructor for character gestures.");

        Key = key;
        Character = null;
        Modifiers = modifiers;
    }

    /// <summary>Parses a textual gesture using canonical names and supported aliases.</summary>
    /// <param name="value">The gesture text, such as <c>Ctrl+S</c>.</param>
    /// <returns>The parsed gesture.</returns>
    public static KeyGesture Parse(string value)
    {
        if (!TryParse(value, out var gesture))
            throw new FormatException($"'{value}' is not a valid key gesture.");

        return gesture;
    }

    /// <summary>Attempts to parse a textual gesture.</summary>
    /// <param name="value">The gesture text.</param>
    /// <param name="gesture">The parsed gesture when successful.</param>
    /// <returns><see langword="true"/> when the text is valid.</returns>
    public static bool TryParse(string? value, out KeyGesture gesture)
    {
        gesture = default;
        if (!KeyGestureSyntax.TryParse(value, out var mainKey, out var character, out var modifiers))
            return false;

        gesture = character.HasValue
            ? new KeyGesture(character.Value, modifiers)
            : new KeyGesture(mainKey, modifiers);
        return true;
    }

    /// <summary>Creates a gesture from a normalized keyboard event.</summary>
    /// <param name="keyEvent">The source event.</param>
    /// <returns>The equivalent gesture.</returns>
    public static KeyGesture FromEvent(KeyEventArgs keyEvent)
    {
        ArgumentNullException.ThrowIfNull(keyEvent);
        if (!TryFromEvent(keyEvent, out var gesture))
            throw new InvalidOperationException("The keyboard event does not contain a logical key.");

        return gesture;
    }

    /// <summary>Attempts to create a gesture from a normalized keyboard event.</summary>
    /// <param name="keyEvent">The source event.</param>
    /// <param name="gesture">The equivalent gesture when successful.</param>
    /// <returns><see langword="true"/> when the event contains a logical key.</returns>
    public static bool TryFromEvent(KeyEventArgs? keyEvent, out KeyGesture gesture)
    {
        gesture = default;
        if (keyEvent is null)
            return false;

        var key = keyEvent.Key;
        if (!Enum.IsDefined(key) || key == KeyboardKey.None)
            return false;

        if (key == KeyboardKey.Character &&
            (keyEvent.Character is not char character || char.IsControl(character) || char.IsSurrogate(character)))
            return false;

        gesture = key == KeyboardKey.Character && keyEvent.Character.HasValue
            ? new KeyGesture(keyEvent.Character.Value, keyEvent.Modifiers)
            : new KeyGesture(key, keyEvent.Modifiers);
        return true;
    }

    /// <summary>Determines whether a normalized event equals this gesture.</summary>
    /// <param name="keyEvent">The event to compare.</param>
    /// <returns><see langword="true"/> when key and modifiers match.</returns>
    public bool Matches(KeyEventArgs keyEvent) =>
        TryFromEvent(keyEvent, out var gesture) && Equals(gesture);

    /// <summary>Returns the canonical <c>Ctrl+Alt+Shift+Win+Key</c> representation.</summary>
    /// <returns>The canonical gesture string.</returns>
    public override string ToString()
    {
        if (Key == KeyboardKey.None)
            return string.Empty;

        var result = new StringBuilder(INITIAL_STRING_CAPACITY);
        var modifiers = Modifiers;
        AppendModifier(result, KeyModifiers.Control, "Ctrl");
        AppendModifier(result, KeyModifiers.Alt, "Alt");
        AppendModifier(result, KeyModifiers.Shift, "Shift");
        AppendModifier(result, KeyModifiers.Meta, "Win");

        if (result.Length > 0)
            result.Append('+');
        result.Append(GetCanonicalKeyName(Key, Character));
        return result.ToString();

        void AppendModifier(StringBuilder builder, KeyModifiers modifier, string name)
        {
            if ((modifiers & modifier) == 0)
                return;
            if (builder.Length > 0)
                builder.Append('+');
            builder.Append(name);
        }
    }

    internal static bool TryParseFunctionKey(ReadOnlySpan<char> token, out KeyboardKey key)
    {
        key = KeyboardKey.None;
        if (token.Length is not (2 or 3) || (token[0] != 'F' && token[0] != 'f'))
            return false;
        if (!int.TryParse(token[1..], out var number) || number is < 1 or > 24)
            return false;

        key = (KeyboardKey)((int)KeyboardKey.F1 + number - 1);
        return true;
    }

    internal static string GetCanonicalKeyName(KeyboardKey key, char? character = null)
    {
        if (key == KeyboardKey.Character)
            return character?.ToString() ?? string.Empty;
        if (key is >= KeyboardKey.F1 and <= KeyboardKey.F24)
            return $"F{(int)key - (int)KeyboardKey.F1 + 1}";

        return key switch
        {
            KeyboardKey.Enter => "Enter",
            KeyboardKey.Tab => "Tab",
            KeyboardKey.Backspace => "Backspace",
            KeyboardKey.Delete => "Delete",
            KeyboardKey.Escape => "Esc",
            KeyboardKey.Space => "Space",
            KeyboardKey.Insert => "Insert",
            KeyboardKey.Up => "Up",
            KeyboardKey.Down => "Down",
            KeyboardKey.Left => "Left",
            KeyboardKey.Right => "Right",
            KeyboardKey.Home => "Home",
            KeyboardKey.End => "End",
            KeyboardKey.PageUp => "PageUp",
            KeyboardKey.PageDown => "PageDown",
            KeyboardKey.CapsLock => "CapsLock",
            KeyboardKey.NumLock => "NumLock",
            KeyboardKey.ScrollLock => "ScrollLock",
            KeyboardKey.PrintScreen => "PrintScreen",
            KeyboardKey.PauseBreak => "PauseBreak",
            KeyboardKey.Menu => "Menu",
            KeyboardKey.VolumeUp => "VolumeUp",
            KeyboardKey.VolumeDown => "VolumeDown",
            KeyboardKey.VolumeMute => "VolumeMute",
            KeyboardKey.Back => "Back",
            KeyboardKey.Forward => "Forward",
            KeyboardKey.Search => "Search",
            KeyboardKey.MediaPlayPause => "MediaPlayPause",
            KeyboardKey.MediaStop => "MediaStop",
            KeyboardKey.MediaNext => "MediaNext",
            KeyboardKey.MediaPrevious => "MediaPrevious",
            _ => string.Empty
        };
    }

    private static void ValidateModifiers(KeyModifiers modifiers)
    {
        if ((modifiers & ~KeyModifiers.All) != 0)
            throw new ArgumentOutOfRangeException(nameof(modifiers));
    }
}
