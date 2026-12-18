using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>Aggregate timing data. A suggested profile requires successful calibration.</summary>
public sealed class ScannerCalibrationResult
{
    private readonly string? _prefix;
    private readonly double _terminatorGap;

    internal ScannerCalibrationResult(GestureCaptureStatus status, int count = 0, int? deviceId = null,
        KeyboardKey terminator = default, double mean = 0, double p95 = 0, double maximum = 0,
        int minLength = 0, string? prefix = null, double terminatorGap = 0)
    {
        Status = status;
        SampleCount = count;
        DeviceId = deviceId;
        Terminator = terminator;
        MeanMilliseconds = mean;
        P95Milliseconds = p95;
        MaximumMilliseconds = maximum;
        MinimumLength = minLength;
        _prefix = prefix;
        _terminatorGap = terminatorGap;
    }

    /// <summary>Terminal outcome.</summary>
    public GestureCaptureStatus Status { get; }
    /// <summary>Number of accepted samples.</summary>
    public int SampleCount { get; }
    /// <summary>Process-local native scanner ID when available.</summary>
    public int? DeviceId { get; }
    /// <summary>Observed Enter or Tab terminator.</summary>
    public KeyboardKey Terminator { get; }
    /// <summary>Mean interval in milliseconds.</summary>
    public double MeanMilliseconds { get; }
    /// <summary>Nearest-rank 95th percentile interval in milliseconds.</summary>
    public double P95Milliseconds { get; }
    /// <summary>Longest measured inter-character interval in milliseconds.</summary>
    public double MaximumMilliseconds { get; }
    /// <summary>Shortest decoded sample excluding the configured prefix.</summary>
    public int MinimumLength { get; }

    /// <summary>Maximum observed decoded length.</summary>
    public int MaximumLength { get; internal init; }
    /// <summary>Number of malformed samples.</summary>
    public int DiscardedSamples { get; internal init; }
    /// <summary>Median inter-character interval.</summary>
    public double MedianMilliseconds { get; internal init; }
    /// <summary>Nearest-rank 99th percentile interval.</summary>
    public double P99Milliseconds { get; internal init; }
    /// <summary>Minimum inter-character interval.</summary>
    public double MinimumMilliseconds { get; internal init; }
    /// <summary>Observed range of inter-character intervals.</summary>
    public double RangeMilliseconds => MaximumMilliseconds - MinimumMilliseconds;

    /// <summary>Checks an independent calibration against the proposed timing, prefix, terminator and length limits.</summary>
    public bool AcceptsValidation(ScannerCalibrationResult validation)
    {
        ArgumentNullException.ThrowIfNull(validation);
        if (Status != GestureCaptureStatus.Success || validation.Status != GestureCaptureStatus.Success) return false;
        var profile = CreateSuggestedProfile("Validation");
        return DeviceId == validation.DeviceId && Terminator == validation.Terminator && _prefix == validation._prefix &&
            validation.MinimumLength >= profile.MinLength &&
            Math.Max(validation.MaximumMilliseconds, validation._terminatorGap) < profile.InterCharacterTimeout.TotalMilliseconds &&
            validation.MaximumMilliseconds <= profile.MaxAverageInterCharacterDelay!.Value.TotalMilliseconds;
    }

    /// <summary>Creates a detached proposal with timing margins. Verify with new samples before using it.</summary>
    public BarcodeScannerProfile CreateSuggestedProfile(string name)
    {
        if (Status != GestureCaptureStatus.Success)
            throw new InvalidOperationException("Successful calibration is required.");
        var result = new BarcodeScannerProfile(name)
        {
            InterCharacterTimeout = TimeSpan.FromMilliseconds(Math.Max(10, Math.Ceiling(Math.Max(MaximumMilliseconds, _terminatorGap) * 1.5))),
            MaxAverageInterCharacterDelay = TimeSpan.FromMilliseconds(Math.Max(5, Math.Ceiling(MaximumMilliseconds * 1.2))),
            MinLength = MinimumLength,
            Prefix = _prefix,
            RequirePrefix = !string.IsNullOrEmpty(_prefix),
            TrimWhitespace = false,
            DeviceId = DeviceId
        };
        result.TerminatorKeys.Clear();
        result.TerminatorKeys.Add(Terminator);
        return result;
    }
}
