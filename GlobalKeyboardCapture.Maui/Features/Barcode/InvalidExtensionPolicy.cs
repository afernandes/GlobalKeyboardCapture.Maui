namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Treatment of a completed longer delimiter whose candidate failed validation.</summary>
public enum InvalidExtensionPolicy
{
    /// <summary>Keep the 2.5 behavior and consume the entire delimiter.</summary>
    Consume,
    /// <summary>On fallback to a valid short scan, replay the unused suffix as new input.</summary>
    Replay
}
