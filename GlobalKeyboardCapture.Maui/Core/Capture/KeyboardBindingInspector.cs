using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal static class KeyboardBindingInspector
{
    internal static IEnumerable<KeyboardBindingCandidate> Candidates(HandlerRegistration[] entries,
        bool sequences, KeyEventArgs? origin = null, ScopeRoute route = default)
    {
        foreach (var entry in entries)
        {
            if (!entry.Active || entry.Scope is { IsEnabled: false } ||
                !KeyboardFilterIntersection.TryResolve(entry, out var filter)) continue;
            if (origin is not null && (!filter.Matches(origin) || !Reachable(route, entry.Scope))) continue;
            if (entry.Handler is IKeyBindingProvider provider)
                foreach (var binding in provider.RegisteredBindings)
                    yield return new(binding, filter, entry.Scope?.Name, entry.Priority, null);
            if (sequences && entry.Handler is KeySequenceHandler handler)
                foreach (var (first, name) in handler.Prefixes())
                    yield return new(new KeyBinding(first), filter, entry.Scope?.Name, entry.Priority, name);
        }
    }

    private static bool Reachable(ScopeRoute route, CaptureScope? scope)
    {
        for (var level = route.Bubble; ; level = level.Parent)
        {
            if (route.Allows(scope, level)) return true;
            if (level is null || level == route.Exclusive) return false;
        }
    }

    internal static IReadOnlyList<KeyboardBindingConflict> Inspect(HandlerRegistration[] entries,
        bool contextual = false, bool stopOnHandled = false, KeyEventArgs? origin = null, ScopeRoute route = default)
    {
        var result = new List<KeyboardBindingConflict>();
        var groups = new Dictionary<KeyGesture, List<KeyboardBindingCandidate>>();
        foreach (var second in Candidates(entries, contextual, origin, route))
        {
            if (!groups.TryGetValue(second.Binding.Gesture, out var group))
                groups[second.Binding.Gesture] = group = [];
            foreach (var first in group)
            {
                if (!first.Binding.Overlaps(second.Binding)) continue;
                var compatible = KeyboardFilterIntersection.TryMerge(first.Filter, second.Filter, out _);
                if (contextual && !compatible) continue;
                var kind = !compatible ? KeyboardConflictKind.Disjoint
                    : first.Sequence is not null || second.Sequence is not null ? KeyboardConflictKind.SequencePrefix
                    : origin is null && first.Scope != second.Scope ? KeyboardConflictKind.ContextDependent
                    : first.Priority != second.Priority && stopOnHandled ? KeyboardConflictKind.Shadowed
                    : first.Binding == second.Binding && first.Filter == second.Filter ? KeyboardConflictKind.Exact
                    : KeyboardConflictKind.PartialOverlap;
                result.Add(new KeyboardBindingConflict
                {
                    First = first.Binding,
                    Second = second.Binding,
                    FirstScope = first.Scope,
                    SecondScope = second.Scope,
                    FirstPriority = first.Priority,
                    SecondPriority = second.Priority,
                    Kind = kind
                });
            }
            group.Add(second);
        }
        return result;
    }
}
