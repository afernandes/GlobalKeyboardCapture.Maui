namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Controls partial scanner and sequence state when routing changes.</summary>
public enum ScopeInterruptionPolicy
{
    /// <summary>Discard partial input for origins whose active route changes.</summary>
    ResetPartialInput,
    /// <summary>Retain progress across routing changes as in 2.2.</summary>
    Preserve
}
