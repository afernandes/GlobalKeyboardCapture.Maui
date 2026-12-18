namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Service-local activity, with no key contents, gestures or payloads.</summary>
/// <param name="IsCapturing">Attached, alive and not suspended.</param>
/// <param name="IsSuspended">A suspension is in effect.</param>
/// <param name="IsDisposed">The service has been disposed.</param>
/// <param name="ActiveWindowCount">Number of attached native views.</param>
/// <param name="ActiveScopeCount">Distinct enabled scopes with active registrations.</param>
/// <param name="ActiveHandlerCount">Enabled registrations.</param>
/// <param name="PendingAsyncActions">Queued handler events excluding currently executing work.</param>
/// <param name="DroppedEvents">Rejected async queue writes.</param>
/// <param name="RejectedScans">Observed scanner rejection diagnostics, including expired frames.</param>
/// <param name="CompletedScans">Completed scanner frames.</param>
/// <param name="LastInputAt">Last native event observed in UTC.</param>
/// <param name="LastSuccessfulScanAt">Last accepted scan in UTC.</param>
/// <param name="TemporaryCaptureCount">Active gesture and calibration requests.</param>
public sealed record KeyboardHealthSnapshot(bool IsCapturing, bool IsSuspended, bool IsDisposed,
    int ActiveWindowCount, int ActiveScopeCount, int ActiveHandlerCount, long PendingAsyncActions,
    long DroppedEvents, long RejectedScans, long CompletedScans, DateTimeOffset? LastInputAt,
    DateTimeOffset? LastSuccessfulScanAt, int TemporaryCaptureCount);
