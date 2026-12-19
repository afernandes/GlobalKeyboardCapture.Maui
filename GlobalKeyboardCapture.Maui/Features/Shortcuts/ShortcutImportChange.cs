namespace GlobalKeyboardCapture.Maui.Core.Models;

/// <summary>One command in an import comparison.</summary>
/// <param name="CommandId">Case-sensitive command identifier.</param>
/// <param name="Current">Existing canonical gesture, when registered.</param>
/// <param name="Proposed">Requested binding, or the default when omitted.</param>
/// <param name="Kind">Effect or validation failure.</param>
public sealed record ShortcutImportChange(string CommandId, string? Current, string? Proposed, ShortcutChangeKind Kind);
