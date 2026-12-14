using GlobalKeyboardCapture.Maui.Core.Execution;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal static class KeyboardBindingInspector
{
    internal static IReadOnlyList<KeyboardBindingConflict> Inspect(HandlerRegistration[] registrations)
    {
        var candidates = new List<(HandlerRegistration Registration, KeyBinding Binding)>();
        foreach (var registration in registrations)
        {
            if (registration.Scope is { IsEnabled: false } || registration.Handler is not IKeyBindingProvider provider) continue;
            foreach (var binding in provider.RegisteredBindings) candidates.Add((registration, binding));
        }
        var conflicts = new List<KeyboardBindingConflict>();
        for (var i = 0; i < candidates.Count; i++)
            for (var j = i + 1; j < candidates.Count; j++)
            {
                var first = candidates[i];
                var second = candidates[j];
                if (!first.Binding.Overlaps(second.Binding)) continue;
                conflicts.Add(new KeyboardBindingConflict
                {
                    First = first.Binding,
                    Second = second.Binding,
                    FirstScope = first.Registration.Scope?.Name,
                    SecondScope = second.Registration.Scope?.Name,
                    FirstPriority = first.Registration.Priority,
                    SecondPriority = second.Registration.Priority
                });
            }
        return conflicts;
    }
}
