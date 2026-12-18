using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Options for capturing one shortcut.</summary>
public sealed class GestureCaptureOptions
{
    /// <summary>Controls continuity of a selected device. Defaults to following its native ID.</summary>
    public KeyboardConnectionPolicy ConnectionPolicy { get; init; }

    /// <summary>Maximum duration. Defaults to ten seconds.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(10);
    /// <summary>Skip events containing only modifier flags.</summary>
    public bool IgnoreModifierOnly { get; init; } = true;
    /// <summary>Cancel on unmodified Escape.</summary>
    public bool CancelOnEscape { get; init; } = true;
    /// <summary>Reserve matching input in the application while awaiting a key.</summary>
    public bool Exclusive { get; init; } = true;
    /// <summary>Restrict capture to matching devices or a window.</summary>
    public KeyboardDeviceFilter? Filter { get; init; }

    /// <summary>How to handle an existing temporary capture.</summary>
    public Core.Execution.TemporaryCapturePolicy Concurrency { get; init; }
}
