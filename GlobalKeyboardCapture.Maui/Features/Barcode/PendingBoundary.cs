namespace GlobalKeyboardCapture.Maui.Handlers;

// Only allocated for ambiguous protocol boundaries. The owner serializes resolution and expiry.
internal sealed class PendingBoundary(ScannerFrame frame, ScanOutcome? outcome, long timestamp)
{
    internal ScannerFrame Frame { get; } = frame;
    internal ScanOutcome? Outcome { get; } = outcome;
    internal long Timestamp { get; } = timestamp;
    internal ITimer? Timer { get; set; }
}
