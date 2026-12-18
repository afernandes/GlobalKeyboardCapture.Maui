namespace GlobalKeyboardCapture.Maui.Core.Models;

/// <summary>Portable shortcut overrides. Storage and user identity belong to the application.</summary>
/// <param name="Id">Stable application-defined identifier.</param>
/// <param name="Name">Display name.</param>
/// <param name="Shortcuts">Mappings by command identifier.</param>
/// <param name="SchemaVersion">Supported schema is 1.</param>
public sealed record KeyboardShortcutProfile(string Id, string Name, IReadOnlyDictionary<string, string> Shortcuts,
    int SchemaVersion = 1);
