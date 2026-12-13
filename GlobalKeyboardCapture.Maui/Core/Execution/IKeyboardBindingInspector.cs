namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Inspects command bindings without modifying registrations.</summary>
public interface IKeyboardBindingInspector
{
    /// <summary>Gets potential overlaps among active registrations without calculating device-filter intersection.</summary>
    /// <returns>A detached list of candidates for review, not guaranteed runtime collisions.</returns>
    IReadOnlyList<KeyboardBindingConflict> GetBindingConflicts();
}
