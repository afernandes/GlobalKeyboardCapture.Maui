namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Detached service counters with no scanned values or device identifiers.</summary>
/// <param name="Summary">Current service health.</param>
/// <param name="Rejections">Rejected frames by cause.</param>
/// <param name="Interruptions">Reset requests by cause, counted per registration.</param>
/// <param name="QueueCapacity">Configured capacity per asynchronous handler.</param>
public sealed record KeyboardHealthDetails(KeyboardHealthSnapshot Summary,
    IReadOnlyDictionary<ScanRejectionReason, long> Rejections,
    IReadOnlyDictionary<InputResetReason, long> Interruptions, int QueueCapacity)
{
    /// <summary>Rejected starts when all isolated sequence sessions were occupied.</summary>
    public long RejectedSequenceSessions { get; init; }
    /// <summary>Rejected scanner starts caused by capacity limits.</summary>
    public long RejectedScannerSessions => Rejections.GetValueOrDefault(ScanRejectionReason.SessionLimitReached);
}
