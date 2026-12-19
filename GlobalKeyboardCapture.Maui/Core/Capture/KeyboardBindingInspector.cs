using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal static class KeyboardBindingInspector
{
    internal static IReadOnlyList<KeyboardBindingConflict> Inspect(HandlerRegistration[] entries,
        bool contextual = false, bool stopOnHandled = false, KeyEventArgs? origin = null, KeyboardRoutingPlan route = default)
    {
        return Collect(entries, contextual, stopOnHandled, origin, route, null, null, out _);
    }

    private static bool StrictPrefix(string first, string second) =>
        second.Length > first.Length && second[first.Length] == '\u001F' && second.StartsWith(first, StringComparison.Ordinal);

    internal static KeyboardConflictPage Page(HandlerRegistration[] entries, bool stopOnHandled,
        KeyEventArgs? origin, KeyboardRoutingPlan route, KeyboardConflictQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfNegative(query.Offset);
        ArgumentOutOfRangeException.ThrowIfNegative(query.MaxResults);
        var counts = new Dictionary<KeyboardConflictKind, long>();
        var items = Collect(entries, true, stopOnHandled, origin, route, query, counts, out var total);
        return new(items, total, counts);
    }

    private static List<KeyboardBindingConflict> Collect(HandlerRegistration[] entries, bool contextual,
        bool stopOnHandled, KeyEventArgs? origin, KeyboardRoutingPlan route, KeyboardConflictQuery? query,
        Dictionary<KeyboardConflictKind, long>? counts, out long total)
    {
        total = 0;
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
                    var compatible = KeyboardFilterIntersection.Compatible(a.Filter, b.Filter);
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
                    if (query is not null)
                    {
                        if (first.Sequence is { } x && second.Sequence is { } y)
                        {
                            if (x == y) kind = KeyboardConflictKind.IdenticalSequence;
                            else if (!StrictPrefix(x, y) && !StrictPrefix(y, x))
                            {
                                if (!query.IncludeSharedPrefixes) continue;
                                kind = KeyboardConflictKind.SharedPrefix;
                            }
                        }
                        counts![kind] = counts!.GetValueOrDefault(kind) + 1;
                        if (total++ < query.Offset || result.Count >= query.MaxResults) continue;
                    }
                    result.Add(new KeyboardBindingConflict
                    {
                        FirstSequence = query is null ? null : first.Sequence,
                        SecondSequence = query is null ? null : second.Sequence,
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
        var matches = KeyboardBindingIndex.MatchBuiltIns(entries, binding);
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
                if (entry.Handler is not (HotkeyHandler or KeySequenceHandler)) return KeyboardRouteReason.UnknownHandler;
                if (entry.Handler is HotkeyHandler ? !KeyboardEventEligibility.Hotkey(origin) : !KeyboardEventEligibility.Sequence(origin))
                    return KeyboardRouteReason.EventExcluded;
                return matches.Contains(entry.Id) ? KeyboardRouteReason.Conditional : KeyboardRouteReason.Unbound;
            }
            result.Add(new(entry.Id, entry.Scope?.Name, entry.Priority, level, Reason()));
        }
        return result.OrderBy(item => item.Reason is KeyboardRouteReason.Conditional or KeyboardRouteReason.UnknownHandler
            ? item.Level : int.MaxValue).ToArray();
    }
}
