using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Collect timing samples from synthetic keyboard-wedge input.</summary>
public sealed class ScannerCalibrationOptions
{
    /// <summary>Number of complete scans, between 2 and 100.</summary>
    public int SampleCount { get; init; } = 10;
    /// <summary>Optional per-sample feedback. Progress callbacks should return promptly.</summary>
    public IProgress<Handlers.ScannerCalibrationProgress>? Progress { get; init; }
    /// <summary>Number of malformed frames to skip before failing. The default fails on the first invalid frame.</summary>
    public int MaxDiscardedSamples { get; init; }
    /// <summary>Overall deadline.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(1);
    /// <summary>Maximum allowed pause within one synthetic sample.</summary>
    public TimeSpan MaxGap { get; init; } = TimeSpan.FromSeconds(1);
    /// <summary>Optional scanner and window filter.</summary>
    public KeyboardDeviceFilter? Filter { get; init; }

    /// <summary>How to handle an existing temporary capture.</summary>
    public Core.Execution.TemporaryCapturePolicy Concurrency { get; init; }
    /// <summary>Optional known prefix to verify on every sample. No payload is retained.</summary>
    public string? ExpectedPrefix { get; init; }
}
