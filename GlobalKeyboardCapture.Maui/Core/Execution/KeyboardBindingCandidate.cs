using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>One binding with the effective filter inherited from its scope chain.</summary>
/// <param name="Binding">Gesture or first sequence step.</param>
/// <param name="Filter">Effective source criteria.</param>
/// <param name="Scope">Owning scope name.</param>
/// <param name="Priority">Registration priority.</param>
/// <param name="Sequence">Canonical sequence where applicable.</param>
public sealed record KeyboardBindingCandidate(KeyBinding Binding, KeyboardDeviceFilter Filter, string? Scope,
    int Priority, string? Sequence)
{
    /// <summary>Command identifier of a remappable XAML binding, if present.</summary>
    public string? ShortcutId { get; init; }
}
