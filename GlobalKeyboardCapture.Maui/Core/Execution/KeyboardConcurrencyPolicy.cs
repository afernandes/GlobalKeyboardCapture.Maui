namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Controls repeated invocations of one async hotkey.</summary>
public enum KeyboardConcurrencyPolicy
{
    /// <summary>Discard requests while busy.</summary>
    IgnoreWhileRunning,
    /// <summary>Request cancellation and start the replacement immediately.</summary>
    CancelPrevious,
    /// <summary>Run serially, up to the configured pending capacity.</summary>
    Queue,
    /// <summary>Allow concurrent execution.</summary>
    Parallel,
    /// <summary>Retain at most one pending invocation while busy.</summary>
    KeepLatest
}
