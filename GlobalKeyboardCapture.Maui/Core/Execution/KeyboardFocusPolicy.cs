namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Filter for native focus categories. Unknown focus is allowed.</summary>
public enum KeyboardFocusPolicy
{
    /// <summary>Capture regardless of focus.</summary>
    Always,
    /// <summary>Skip recognized text and password editors.</summary>
    IgnoreTextInput,
    /// <summary>Skip recognized password editors.</summary>
    IgnorePasswordInput
}
