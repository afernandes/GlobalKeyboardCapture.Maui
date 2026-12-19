namespace GlobalKeyboardCapture.Maui.Core.Models;

/// <summary>Detached comparison bound to a single service revision. Includes omitted defaults.</summary>
public sealed class ShortcutImportPreview
{
    internal ShortcutImportPreview(object owner, long revision, KeyboardShortcutProfile? profile,
        IReadOnlyList<ShortcutImportChange> changes, ShortcutProfileResult validation)
    {
        Owner = owner;
        Revision = revision;
        Profile = profile;
        Changes = changes;
        Validation = validation;
    }

    internal object Owner { get; }
    /// <summary>Revision of the current shortcut bindings when inspected.</summary>
    public long Revision { get; }
    /// <summary>Profile parsed from JSON, or null when its structure was invalid.</summary>
    public KeyboardShortcutProfile? Profile { get; }
    /// <summary>One entry per command including unknown identifiers.</summary>
    public IReadOnlyList<ShortcutImportChange> Changes { get; }
    /// <summary>Profile validation, excluding bindings outside the shortcut service.</summary>
    public ShortcutProfileResult Validation { get; }
}
