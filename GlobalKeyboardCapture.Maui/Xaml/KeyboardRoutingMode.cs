namespace GlobalKeyboardCapture.Maui.Xaml;

/// <summary>Controls the window boundary for a visible page shortcut.</summary>
public enum KeyboardRoutingMode
{
    /// <summary>Use the owning window on Windows and Android, and application routing on Apple.</summary>
    Automatic,
    /// <summary>Accept input from all application windows.</summary>
    Application,
    /// <summary>Require an identifiable owning window. Inactive on unsupported platforms.</summary>
    Window
}
