using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Inspects overlapping registrations without allocating a record per matching pair.</summary>
public interface IKeyboardConflictQueries
{
    /// <summary>Returns a page in catalog order and exact counts across the full query.</summary>
    KeyboardConflictPage FindConflicts(KeyboardConflictQuery query, KeyEventArgs? origin = null);

    /// <summary>Counts by category without materializing the pairs.</summary>
    IReadOnlyDictionary<KeyboardConflictKind, long> GetConflictSummary(KeyEventArgs? origin = null);
}
