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
    SessionLimitReached,
    /// <summary>The decoded numeric format or check digit was invalid.</summary>
    InvalidFormat,
    /// <summary>A transformation failed or declined the code.</summary>
    TransformationFailed,
    /// <summary>A custom predicate failed or declined the code.</summary>
    ValidationFailed,
    /// <summary>A repeated value was rejected by the configured policy.</summary>
    Duplicate
}
