namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Arbitrates simultaneous candidates from the same device connection.</summary>
public enum ScannerMatchPolicy
{
    /// <summary>Prefer the first valid configured profile. Reserve an optional trailing delimiter after fixed frames.</summary>
    FirstValid,
    /// <summary>Prefer the highest priority at the same boundary, then configuration order.</summary>
    HighestPriority,
    /// <summary>Wait for extensions of a matching delimiter, falling back at the inter-character deadline.</summary>
    LongestMatch,
    /// <summary>Deliver each successful profile independently, including overlapping frames.</summary>
    Independent
}
