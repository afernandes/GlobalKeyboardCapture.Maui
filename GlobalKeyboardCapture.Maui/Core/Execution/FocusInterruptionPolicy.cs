namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Defines how built-in recognizers respond to an event excluded by focus policy.</summary>
public enum FocusInterruptionPolicy
{
    /// <summary>Skip the event and preserve partial input, as in version 2.0.</summary>
    Preserve,
    /// <summary>Discard unfinished scans and sequence candidates from the same input source.</summary>
    ResetPartialInput
}
