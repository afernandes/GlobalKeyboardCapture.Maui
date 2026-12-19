namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Options for inspecting the current catalog. Use the same catalog version when paging.</summary>
public sealed record KeyboardConflictQuery
{
    /// <summary>Maximum number of records to materialize. Zero requests counts only.</summary>
    public int MaxResults { get; init; } = 50;

    /// <summary>Number of matching pairs to skip.</summary>
    public int Offset { get; init; }

    /// <summary>Also include sibling sequences with a shared start but no strict prefix relationship.</summary>
    public bool IncludeSharedPrefixes { get; init; }
}
