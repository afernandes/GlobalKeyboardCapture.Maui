using GlobalKeyboardCapture.Maui.Core.Execution;

namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>One calibration update, without scanned content.</summary>
/// <param name="Accepted">Complete samples.</param>
/// <param name="Requested">Target number of samples.</param>
/// <param name="Discarded">Inconsistent samples.</param>
/// <param name="Reason">Reason when a sample was discarded.</param>
public sealed record ScannerCalibrationProgress(int Accepted, int Requested, int Discarded, string? Reason);
