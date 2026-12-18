using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Collect timing samples from synthetic keyboard-wedge input.</summary>
public sealed class ScannerCalibrationOptions
{
    /// <summary>Number of complete scans, between 2 and 100.</summary>
    public int SampleCount { get; init; } = 10;
    /// <summary>Overall deadline.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(1);
    /// <summary>Maximum allowed pause within one synthetic sample.</summary>
    public TimeSpan MaxGap { get; init; } = TimeSpan.FromSeconds(1);
    /// <summary>Optional scanner and window filter.</summary>
    public KeyboardDeviceFilter? Filter { get; init; }
    /// <summary>Optional known prefix to verify on every sample. No payload is retained.</summary>
    public string? ExpectedPrefix { get; init; }
}
