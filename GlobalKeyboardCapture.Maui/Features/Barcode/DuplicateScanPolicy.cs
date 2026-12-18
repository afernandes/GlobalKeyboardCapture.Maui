namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Handling of consecutive equal decoded codes per profile and source.</summary>
public enum DuplicateScanPolicy
{
    /// <summary>Deliver all codes without retaining previous values.</summary>
    Allow,
    /// <summary>Flag repeated codes and deliver them.</summary>
    Report,
    /// <summary>Consume repeated codes silently.</summary>
    Ignore,
    /// <summary>Consume repeated codes and emit a rejection.</summary>
    Reject
}
