namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>A potential overlap across handler registrations. Device filters may prevent co-activation.</summary>
public sealed record KeyboardBindingConflict
{
    /// <summary>Canonical first sequence, separated by U+001F, for detailed queries.</summary>
    public string? FirstSequence { get; init; }
    /// <summary>Canonical second sequence, separated by U+001F, for detailed queries.</summary>
    public string? SecondSequence { get; init; }
    /// <summary>Gets the potential relationship between the two commands.</summary>
    public KeyboardConflictKind Kind { get; init; }
    /// <summary>First overlapping binding.</summary>
    public KeyBinding First { get; init; }
    /// <summary>Second overlapping binding.</summary>
    public KeyBinding Second { get; init; }
    /// <summary>First scope name, or null for an application registration.</summary>
    public string? FirstScope { get; init; }
    /// <summary>Second scope name.</summary>
    public string? SecondScope { get; init; }
    /// <summary>First handler priority.</summary>
    public int FirstPriority { get; init; }
    /// <summary>Second handler priority.</summary>
    public int SecondPriority { get; init; }
}
