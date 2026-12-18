using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Queries command registrations without depending on the service implementation.</summary>
public interface IKeyboardBindingCatalog : IKeyboardBindingInspector
{
    /// <summary>Returns a detached snapshot of enabled bindings.</summary>
    IReadOnlyList<KeyBinding> GetRegisteredBindings();
    /// <summary>Finds matching hotkeys and sequence prefixes with compatible filters.</summary>
    IReadOnlyList<KeyboardBindingCandidate> FindBindings(KeyBinding binding, KeyboardDeviceFilter? filter = null);
    /// <summary>Returns overlaps after intersecting inherited filters and optional origin routing.</summary>
    IReadOnlyList<KeyboardBindingConflict> AnalyzeConflicts(KeyEventArgs? origin = null);
}
