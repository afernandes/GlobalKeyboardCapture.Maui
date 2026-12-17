namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>Outcome of a scanner read or terminal state of a stream.</summary>
public enum BarcodeReadStatus
{
    /// <summary>A decoded frame is available.</summary>
    Success,
    /// <summary>The read deadline elapsed.</summary>
    Timeout,
    /// <summary>The caller requested cancellation.</summary>
    Canceled,
    /// <summary>The selected keyboard disconnected.</summary>
    DeviceDisconnected,
    /// <summary>The scanner rejected a frame.</summary>
    Rejected,
    /// <summary>The scope was disabled or closed.</summary>
    ScopeEnded,
    /// <summary>Capture stopped, was suspended or is unavailable.</summary>
    Unavailable,
    /// <summary>The bounded stream could not accept a frame. Reconcile before restarting.</summary>
    Overflow
}
