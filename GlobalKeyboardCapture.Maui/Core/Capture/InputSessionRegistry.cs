using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

// Owners serialize access. Never evict an in-flight frame to admit a new origin.
internal sealed class InputSessionRegistry<T>(Action<T> release) where T : class
{
    private const int Limit = 64;
    private readonly Dictionary<KeyboardSourceId, T> _items = [];
    public Dictionary<KeyboardSourceId, T>.Enumerator GetEnumerator() => _items.GetEnumerator();
    internal bool Full => _items.Count >= Limit;
    internal Dictionary<KeyboardSourceId, T>.ValueCollection Values => _items.Values;
    internal bool TryGetValue(KeyboardSourceId key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out T? session) => _items.TryGetValue(key, out session);
    internal void Add(KeyboardSourceId key, T item)
    {
        if (Full) throw new InvalidOperationException("Session capacity reached.");
        _items.Add(key, item);
    }

    internal void Remove(KeyboardSourceId key)
    {
        if (_items.Remove(key, out var item)) release(item);
    }

    internal void Clear()
    {
        foreach (var item in Values) release(item);
        _items.Clear();
    }
}
