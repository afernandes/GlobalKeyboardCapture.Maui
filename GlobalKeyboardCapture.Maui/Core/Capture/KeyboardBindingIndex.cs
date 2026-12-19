using System.Runtime.CompilerServices;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.Core.Services;

// A registry publish replaces the array and therefore retires its cache. Third-party
// providers have no version contract and are queried afresh outside service locks.
internal sealed class KeyboardBindingIndex
{
    private static readonly ConditionalWeakTable<HandlerRegistration[], KeyboardBindingIndex> Cache = new();
    private static readonly ConditionalWeakTable<HandlerRegistration[], KeyboardBindingIndex> BuiltIns = new();
    private readonly long[] _versions;
    private readonly bool _volatile;
    internal readonly Dictionary<KeyGesture, List<(HandlerRegistration Entry, KeyboardBindingCandidate Item)>> Groups = [];

    private static long Version(HandlerRegistration entry) => entry.Handler switch
    {
        HotkeyHandler h => h.BindingVersion,
        KeySequenceHandler s => s.BindingVersion,
        IKeyBindingProvider => -1,
        _ => 0
    };

    private KeyboardBindingIndex(HandlerRegistration[] entries, bool builtIns = false)
    {
        _versions = new long[entries.Length];
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            _versions[i] = Version(entry);
            if (builtIns && _versions[i] < 0) continue;
            _volatile |= _versions[i] < 0;
            if (!entry.Active || !KeyboardFilterIntersection.TryResolve(entry, out var filter)) continue;
            void Add(KeyBinding binding, string? sequence)
            {
                if (!Groups.TryGetValue(binding.Gesture, out var items))
                    Groups[binding.Gesture] = items = [];
                items.Add((entry, new(binding, filter, entry.Scope?.Name, entry.Priority, sequence) { ShortcutId = (entry.Handler as HotkeyHandler)?.ShortcutId }));
            }
            if (entry.Handler is IKeyBindingProvider provider)
            {
                if (entry.Scope is { IsEnabled: false } && _versions[i] < 0) continue;
                foreach (var binding in provider.RegisteredBindings) Add(binding, null);
            }
            if (entry.Handler is KeySequenceHandler sequences)
                foreach (var (first, name) in sequences.Prefixes()) Add(new(first), name);
        }
    }

    private bool Current(HandlerRegistration[] entries)
    {
        if (_volatile) return false;
        for (var i = 0; i < entries.Length; i++)
            if (Version(entries[i]) != _versions[i]) return false;
        return true;
    }

    internal static KeyboardBindingIndex Get(HandlerRegistration[] entries)
    {
        if (Cache.TryGetValue(entries, out var index) && index.Current(entries)) return index;
        var next = new KeyboardBindingIndex(entries);
        if (!next._volatile) Cache.AddOrUpdate(entries, next);
        return next;
    }

    internal static HashSet<long> MatchBuiltIns(HandlerRegistration[] entries, KeyBinding binding)
    {
        if (!Cache.TryGetValue(entries, out var index) || !index.Current(entries))
        {
            if (!BuiltIns.TryGetValue(entries, out index) || !index.Current(entries))
            {
                index = new(entries, true);
                BuiltIns.AddOrUpdate(entries, index);
            }
        }
        var result = new HashSet<long>();
        if (index.Groups.TryGetValue(binding.Gesture, out var group))
            foreach (var (entry, item) in group)
                if (item.Binding.Overlaps(binding)) result.Add(entry.Id);
        return result;
    }

    internal IReadOnlyList<KeyboardBindingCandidate> Find(KeyBinding binding, KeyboardDeviceFilter? filter)
    {
        var result = new List<KeyboardBindingCandidate>();
        if (Groups.TryGetValue(binding.Gesture, out var group))
            foreach (var (entry, item) in group)
                if (entry.Active && entry.Scope is not { IsEnabled: false } && item.Binding.Overlaps(binding)
                    && KeyboardFilterIntersection.TryMerge(item.Filter, filter, out _)) result.Add(item);
        return result;
    }
}
