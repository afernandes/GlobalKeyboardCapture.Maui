namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>First failed calibration check.</summary>
public enum ScannerValidationFailure
{
    /// <summary>Accepted.</summary>
    None,
    /// <summary>At least one series did not complete.</summary>
    InsufficientSamples,
    /// <summary>The same collection was supplied twice.</summary>
    SameCalibrationSession,
    /// <summary>Source device changed.</summary>
    DifferentDevice,
    /// <summary>Connection changed.</summary>
    DifferentConnection,
    /// <summary>Terminator changed.</summary>
    DifferentTerminator,
    /// <summary>Configured prefix changed.</summary>
    UnexpectedPrefix,
    /// <summary>Payload is too short.</summary>
    LengthOutOfRange,
    /// <summary>One gap reached the inter-character deadline.</summary>
    InterCharacterTimeoutExceeded,
    /// <summary>A frame average exceeded the speed limit.</summary>
    AverageDelayExceeded
}
