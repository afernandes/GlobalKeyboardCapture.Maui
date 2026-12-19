namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>A detached result of one catalog inspection.</summary>
/// <param name="Items">Requested pairs.</param>
/// <param name="TotalCount">Number of matching pairs before paging.</param>
/// <param name="Counts">Counts by category before paging, omitting zero counts.</param>
public sealed record KeyboardConflictPage(IReadOnlyList<KeyboardBindingConflict> Items, long TotalCount,
    IReadOnlyDictionary<KeyboardConflictKind, long> Counts)
{
    /// <summary>Whether any matching pair was omitted.</summary>
    public bool IsTruncated => Items.Count < TotalCount;
}
