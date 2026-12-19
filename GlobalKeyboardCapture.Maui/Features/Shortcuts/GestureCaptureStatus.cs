namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Outcome of a temporary input session.</summary>
public enum GestureCaptureStatus
{
    /// <summary>The requested input was received.</summary>
    Success,
    /// <summary>Escape or caller cancellation ended capture.</summary>
    Canceled,
    /// <summary>The deadline expired.</summary>
    Timeout,
    /// <summary>Capture was suspended, detached or disposed.</summary>
    Unavailable,
    /// <summary>The key does not represent a supported gesture.</summary>
    InvalidGesture,
    /// <summary>Samples were inconsistent or did not provide usable timing data.</summary>
    InconsistentSamples,
    /// <summary>A competing request already owns the requested input.</summary>
    Busy,
    /// <summary>A context change interrupted the current sample.</summary>
    Interrupted,
    /// <summary>Multiple connected devices match the requested reconnection descriptor.</summary>
    AmbiguousDevice
}
