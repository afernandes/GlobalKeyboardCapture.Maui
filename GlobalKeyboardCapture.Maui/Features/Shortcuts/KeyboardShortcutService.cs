using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

/// <summary>Maintains validated shortcut profiles independently of application persistence.</summary>
public sealed class KeyboardShortcutService : IKeyboardShortcutService, IKeyboardShortcutProfiles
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
        return Apply(mappings, false, true).Success;
    }

    /// <inheritdoc/>
    public KeyboardShortcutProfile ExportProfile(string id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new(id, name, Export());
    }

    /// <inheritdoc/>
    public ShortcutProfileResult Validate(KeyboardShortcutProfile profile) => Profile(profile, false);

    /// <inheritdoc/>
    public ShortcutProfileResult TryActivate(KeyboardShortcutProfile profile) => Profile(profile, true);

    private ShortcutProfileResult Profile(KeyboardShortcutProfile profile, bool commit)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.SchemaVersion != 1 || string.IsNullOrWhiteSpace(profile.Id) ||
            string.IsNullOrWhiteSpace(profile.Name) || profile.Shortcuts is null)
            return new(false, new Dictionary<string, string> { [""] = "Invalid metadata or unsupported profile version." });
        return Apply(profile.Shortcuts, true, commit);
    }

    private ShortcutProfileResult Apply(IReadOnlyDictionary<string, string> mappings, bool replace, bool commit)
    {
        var issues = new Dictionary<string, string>(StringComparer.Ordinal);
        var changes = new Dictionary<string, KeyGesture>(StringComparer.Ordinal);
        foreach (var (id, text) in mappings)
        {
            if (!_defaults.ContainsKey(id)) issues[id] = "Unknown command.";
            else if (!KeyGesture.TryParse(text, out var gesture)) issues[id] = "Invalid gesture.";
            else changes[id] = gesture;
        }
        HashSet<string> changed;
        lock (_gate)
        {
            var next = new Dictionary<string, KeyGesture>(replace ? _defaults : _current, StringComparer.Ordinal);
            foreach (var (id, gesture) in changes) next[id] = gesture;
            var assigned = new Dictionary<KeyGesture, string>();
            foreach (var (id, gesture) in next)
            {
                if (assigned.TryGetValue(gesture, out var other))
                {
                    issues.TryAdd(id, $"Conflicts with {other}.");
                    issues.TryAdd(other, $"Conflicts with {id}.");
                }
                else assigned.Add(gesture, id);
            }
            if (issues.Count != 0 || !commit) return new(issues.Count == 0, issues);
            changed = next.Keys.Where(id => next[id] != _current[id]).ToHashSet(StringComparer.Ordinal);
            _current = next;
        }
        if (changed.Count > 0) Notify(new ShortcutChanges(changed));
        return new(true, issues);
    }

    /// <inheritdoc/>
    public void Reset() => Apply(new Dictionary<string, string>(), true, true);

    private void Notify(ShortcutChanges args)
    {
        if (Changed is not { } observers) return;
        foreach (EventHandler observer in observers.GetInvocationList())
        {
            try { observer(this, args); }
            catch (Exception error) { System.Diagnostics.Debug.WriteLine(error.GetType().Name); }
        }
    }
}
