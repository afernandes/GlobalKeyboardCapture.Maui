namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Reason a scanner profile discarded input.</summary>
public enum ScanRejectionReason
{
    /// <summary>Decoded payload below the configured minimum.</summary>
    TooShort,
    /// <summary>Raw frame exceeded the configured maximum.</summary>
    TooLong,
    /// <summary>Inter-character timeout expired.</summary>
    Timeout,
    /// <summary>Required prefix absent.</summary>
    MissingPrefix,
    /// <summary>Required suffix absent.</summary>
    MissingSuffix,
    /// <summary>Mean interval exceeded the profile threshold.</summary>
    TypingTooSlow,
    /// <summary>All available source sessions are busy.</summary>
    SessionLimitReached
}
