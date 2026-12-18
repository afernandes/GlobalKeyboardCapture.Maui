namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>Scanner lifecycle events.</summary>
public enum ScannerStage
{
    /// <summary>Receiving payload.</summary>
    Receiving,
    /// <summary>A partial delimiter or a competing longer protocol is pending.</summary>
    WaitingForTerminator,
    /// <summary>A frame was accepted.</summary>
    Completed,
    /// <summary>A frame was rejected.</summary>
    Rejected,
    /// <summary>The inter-character deadline elapsed.</summary>
    Expired,
    /// <summary>Input was interrupted.</summary>
    Interrupted
}
