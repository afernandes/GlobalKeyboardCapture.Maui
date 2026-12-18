using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal static class KeyboardBindingInspector
{
    internal static IReadOnlyList<KeyboardBindingConflict> Inspect(HandlerRegistration[] entries,
        bool contextual = false, bool stopOnHandled = false, KeyEventArgs? origin = null, KeyboardRoutingPlan route = default)
    {
        var result = new List<KeyboardBindingConflict>();
        foreach (var group in KeyboardBindingIndex.Get(entries).Groups.Values)
        {
            if (group.Count < 2) continue;
            bool Eligible(HandlerRegistration entry, KeyboardBindingCandidate item) =>
                entry.Active && entry.Scope is not { IsEnabled: false } && (contextual || item.Sequence is null) &&
                (origin is null || (item.Filter.Matches(origin) && route.Level(entry.Scope) >= 0));
            for (var j = 1; j < group.Count; j++)
            {
                var (right, b) = group[j];
                if (!Eligible(right, b)) continue;
                for (var i = 0; i < j; i++)
                {
                    var (left, a) = group[i];
                    if (!Eligible(left, a) || !a.Binding.Overlaps(b.Binding)) continue;
                    var compatible = KeyboardFilterIntersection.TryMerge(a.Filter, b.Filter, out _);
                    if (contextual && !compatible) continue;
                    var l = route.Level(left.Scope);
                    var r = route.Level(right.Scope);
                    var (first, second) = l > r ? (b, a) : (a, b);
                    var kind = !compatible ? KeyboardConflictKind.Disjoint
                        : first.Sequence is not null || second.Sequence is not null ? KeyboardConflictKind.SequencePrefix
                        : l != r || (origin is null && left.Scope != right.Scope) ? KeyboardConflictKind.ContextDependent
                        : first.Priority != second.Priority && stopOnHandled ? KeyboardConflictKind.Shadowed
                        : first.Binding == second.Binding && HandlerRegistry.Equivalent(first.Filter, second.Filter)
                            ? KeyboardConflictKind.Exact : KeyboardConflictKind.PartialOverlap;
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
            }
        }
        return result;
    }

    internal static IReadOnlyList<KeyboardRouteDecision> Explain(HandlerRegistration[] entries, KeyboardRoutingPlan route,
        KeyBinding binding, KeyEventArgs origin, KeyboardRouteReason? excluded)
    {
        var result = new List<KeyboardRouteDecision>();
        foreach (var entry in entries)
        {
            var level = route.Level(entry.Scope);
            KeyboardRouteReason Reason()
            {
                if (excluded.HasValue) return excluded.Value;
                if (!entry.Active || entry.Scope is { IsEnabled: false }) return KeyboardRouteReason.Inactive;
                if (!KeyboardFilterIntersection.TryResolve(entry, out var filter) || !filter.Matches(origin))
                    return KeyboardRouteReason.SourceMismatch;
                if (level < 0) return KeyboardRouteReason.OutsideRoute;
                var bound = entry.Handler switch
                {
                    HotkeyHandler h => h.RegisteredBindings.Any(item => item.Overlaps(binding)),
                    KeySequenceHandler s => s.Prefixes().Any(item => item.First == binding.Gesture),
                    _ => (bool?)null
                };
                return bound switch
                {
                    true => KeyboardRouteReason.Conditional,
                    false => KeyboardRouteReason.Unbound,
                    null => KeyboardRouteReason.UnknownHandler
                };
            }
            result.Add(new(entry.Id, entry.Scope?.Name, entry.Priority, level, Reason()));
        }
        return result.OrderBy(item => item.Reason is KeyboardRouteReason.Conditional or KeyboardRouteReason.UnknownHandler
            ? item.Level : int.MaxValue).ToArray();
    }
}
