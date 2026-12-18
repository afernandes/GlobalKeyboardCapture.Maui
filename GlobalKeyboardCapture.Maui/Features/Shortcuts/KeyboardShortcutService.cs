using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

/// <summary>Maintains validated shortcut profiles independently of application persistence.</summary>
public sealed class KeyboardShortcutService : IKeyboardShortcutService
{
    private readonly object _gate = new();
    private readonly Dictionary<string, KeyGesture> _defaults = new(StringComparer.Ordinal);
    private Dictionary<string, KeyGesture> _current;

    /// <summary>Validates the default identifiers and normalized gestures.</summary>
    public KeyboardShortcutService(IEnumerable<KeyValuePair<string, string>> defaults)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        var used = new HashSet<KeyGesture>();
        foreach (var (id, text) in defaults)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            var gesture = KeyGesture.Parse(text);
            if (!used.Add(gesture)) throw new ArgumentException("Default shortcut conflict.", nameof(defaults));
            _defaults.Add(id, gesture);
        }
        _current = _defaults;
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public bool TryGetGesture(string id, out KeyGesture gesture)
    {
        lock (_gate) return _current.TryGetValue(id, out gesture);
    }

    /// <inheritdoc/>
    public bool TryRebind(string id, KeyGesture gesture) =>
        gesture != default && TryImport(new Dictionary<string, string> { [id] = gesture.ToString() });

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> Export()
    {
        lock (_gate) return _current.ToDictionary(x => x.Key, x => x.Value.ToString(), StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public bool TryImport(IReadOnlyDictionary<string, string> mappings)
    {
        ArgumentNullException.ThrowIfNull(mappings);
        var changes = new Dictionary<string, KeyGesture>(StringComparer.Ordinal);
        foreach (var (id, text) in mappings)
        {
            if (!_defaults.ContainsKey(id) || !KeyGesture.TryParse(text, out var gesture)) return false;
            changes.Add(id, gesture);
        }
        lock (_gate)
        {
            var next = new Dictionary<string, KeyGesture>(_current, StringComparer.Ordinal);
            foreach (var (id, gesture) in changes) next[id] = gesture;
            if (next.Values.Distinct().Count() != next.Count) return false;
            if (changes.All(item => _current[item.Key] == item.Value)) return true;
            _current = next;
        }
        Notify();
        return true;
    }

    /// <inheritdoc/>
    public void Reset()
    {
        lock (_gate)
        {
            if (ReferenceEquals(_current, _defaults)) return;
            _current = _defaults;
        }
        Notify();
    }

    private void Notify()
    {
        if (Changed is not { } observers) return;
        foreach (EventHandler observer in observers.GetInvocationList())
        {
            try { observer(this, EventArgs.Empty); }
            catch (Exception error) { System.Diagnostics.Debug.WriteLine(error.GetType().Name); }
        }
    }
}
