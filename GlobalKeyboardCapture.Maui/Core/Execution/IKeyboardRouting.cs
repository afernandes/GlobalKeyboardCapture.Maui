using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Explains built-in routing without running handlers, commands or predicates.</summary>
public interface IKeyboardRouting
{
    /// <summary>Returns conditional candidates in dispatch order followed by excluded registrations.</summary>
    IReadOnlyList<KeyboardRouteDecision> Explain(KeyBinding binding, KeyEventArgs origin);
}
