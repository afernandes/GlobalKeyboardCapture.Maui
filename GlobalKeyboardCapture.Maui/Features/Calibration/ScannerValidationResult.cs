namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>Outcome of comparing independent series. Times are in milliseconds.</summary>
/// <param name="FailureReason">First failed check.</param>
/// <param name="ExpectedTimeout">Suggested maximum gap.</param>
/// <param name="ObservedMaximum">Largest gap including the terminator.</param>
/// <param name="ObservedAverage">Largest mean payload interval among samples.</param>
/// <param name="SampleCount">Accepted validation frames.</param>
public sealed record ScannerValidationResult(ScannerValidationFailure FailureReason, double ExpectedTimeout,
    double ObservedMaximum, double ObservedAverage, int SampleCount)
{
    /// <summary>Whether all checks passed.</summary>
    public bool IsValid => FailureReason == ScannerValidationFailure.None;
}
