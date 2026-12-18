using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Interfaces;

/// <summary>Validates and replaces shortcut preferences atomically.</summary>
public interface IKeyboardShortcutProfiles
{
    /// <summary>Checks a complete profile against application defaults without applying it.</summary>
    ShortcutProfileResult Validate(KeyboardShortcutProfile profile);
    /// <summary>Applies overrides to the original defaults, discarding preferences of the preceding user.</summary>
    ShortcutProfileResult TryActivate(KeyboardShortcutProfile profile);
    /// <summary>Creates a detached profile with canonical gestures.</summary>
    KeyboardShortcutProfile ExportProfile(string id, string name);
}
