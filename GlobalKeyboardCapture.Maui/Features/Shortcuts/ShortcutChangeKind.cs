namespace GlobalKeyboardCapture.Maui.Core.Models;

/// <summary>Effect of one imported command.</summary>
public enum ShortcutChangeKind
{
    /// <summary>Binding would stay the same.</summary>
    Unchanged,
    /// <summary>Binding would change.</summary>
    Changed,
    /// <summary>Omitted override would return to its default.</summary>
    RestoredDefault,
    /// <summary>Command is not registered.</summary>
    UnknownCommand,
    /// <summary>Gesture failed parsing.</summary>
    InvalidGesture,
    /// <summary>More than one command requests this gesture.</summary>
    Conflict
}
