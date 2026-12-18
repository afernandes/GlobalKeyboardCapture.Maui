namespace GlobalKeyboardCapture.Maui.Core.Models;

/// <summary>Selects which inputs may advance a shared sequence.</summary>
public enum SequenceIsolationMode
{
    /// <summary>Reset partial progress on a source change (default).</summary>
    ResetOnSourceChange,
    /// <summary>Separate state per platform, window, device and connection.</summary>
    PerSource,
    /// <summary>Share progress between devices in a window.</summary>
    PerWindow,
    /// <summary>Share progress between windows for the same device connection.</summary>
    PerDevice
}
