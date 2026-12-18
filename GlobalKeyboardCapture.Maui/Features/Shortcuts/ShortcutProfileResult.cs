namespace GlobalKeyboardCapture.Maui.Core.Models;

/// <summary>Validation or activation result. Issues identify invalid or conflicting command identifiers.</summary>
/// <param name="Success">True when all overrides are valid.</param>
/// <param name="Issues">Errors keyed by command identifier, or the empty key for profile metadata.</param>
public sealed record ShortcutProfileResult(bool Success, IReadOnlyDictionary<string, string> Issues);
