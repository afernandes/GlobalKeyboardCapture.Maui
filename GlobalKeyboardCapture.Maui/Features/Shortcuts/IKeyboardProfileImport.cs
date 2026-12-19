using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Interfaces;

/// <summary>Previews a complete profile against the current shortcut revision.</summary>
public interface IKeyboardProfileImport
{
    /// <summary>Parses and compares a profile without changing the active bindings.</summary>
    ShortcutImportPreview PreviewImport(string? json);

    /// <summary>Commits the validated preview only if the same service and revision are still active.</summary>
    ShortcutProfileResult TryApply(ShortcutImportPreview preview);
}
