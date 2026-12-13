namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Native focus category, without retaining a control.</summary>
public enum KeyboardFocusKind
{
    /// <summary>No focus information available.</summary>
    Unknown,
    /// <summary>Focus outside an editor.</summary>
    Other,
    /// <summary>Editable text control.</summary>
    Text,
    /// <summary>Recognized password control.</summary>
    Password
}
