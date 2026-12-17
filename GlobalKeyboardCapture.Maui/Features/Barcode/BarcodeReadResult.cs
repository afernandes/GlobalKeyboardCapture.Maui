using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>One scanner outcome. Only successful outcomes carry decoded data.</summary>
public sealed class BarcodeReadResult
{
    internal BarcodeReadResult(BarcodeReadStatus status, BarcodeScanResult? scan = null, ScanRejection? rejection = null)
    {
        Status = status;
        Scan = scan;
        Rejection = rejection;
    }

    /// <summary>Gets the outcome of this read.</summary>
    public BarcodeReadStatus Status { get; }
    /// <summary>Gets the decoded scan, including the input device.</summary>
    public BarcodeScanResult? Scan { get; }
    /// <summary>Gets content-free validation details when a frame was rejected.</summary>
    public ScanRejection? Rejection { get; }
    /// <summary>Gets whether this result contains a scan.</summary>
    public bool IsSuccess => Status == BarcodeReadStatus.Success;
    /// <summary>Gets the accepted value, if any.</summary>
    public string? Value => Scan?.Value;
}
