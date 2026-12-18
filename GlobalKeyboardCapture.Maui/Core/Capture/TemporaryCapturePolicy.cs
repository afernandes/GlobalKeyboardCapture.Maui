namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Controls concurrent gesture and calibration requests in a capture service.</summary>
public enum TemporaryCapturePolicy
{
    /// <summary>Allow simultaneous requests only when filters are disjoint.</summary>
    AllowIndependent,
    /// <summary>Require the entire service to have no temporary request.</summary>
    RejectIfBusy,
    /// <summary>Cancel previous requests with overlapping filters.</summary>
    CancelPrevious
}
