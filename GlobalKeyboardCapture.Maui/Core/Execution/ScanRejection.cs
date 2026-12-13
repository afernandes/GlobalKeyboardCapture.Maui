namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Content-free rejection metadata. A null profile indicates a source-wide limit.</summary>
public sealed record ScanRejection(string? ProfileName, ScanRejectionReason Reason, long WindowId);
