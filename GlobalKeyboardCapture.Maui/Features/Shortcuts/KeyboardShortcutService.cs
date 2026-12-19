using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

/// <summary>Maintains validated shortcut profiles independently of application persistence.</summary>
public sealed class KeyboardShortcutService : IKeyboardShortcutService, IKeyboardShortcutProfiles, IKeyboardProfileImport
{
    private readonly object _gate = new();
    private readonly object _identity = new();
    private long _revision;

    private static ShortcutProfileResult Invalid(string issue) =>
        new(false, new Dictionary<string, string> { [""] = issue });

    /// <inheritdoc/>
    public ShortcutImportPreview PreviewImport(string? json)
    {
        if (!KeyboardShortcutJson.TryDeserialize(json, out var parsed))
            return new(_identity, Interlocked.Read(ref _revision), null, [], Invalid("Invalid JSON or unsupported schema."));

        var profile = parsed with
        {
            Shortcuts = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(
                new Dictionary<string, string>(parsed.Shortcuts, StringComparer.Ordinal))
        };
        var validation = Validate(profile);
        var changes = new List<ShortcutImportChange>();
        lock (_gate)
        {
            foreach (var (id, fallback) in _defaults)
            {
                bool supplied = profile.Shortcuts.TryGetValue(id, out var raw);
                var valid = KeyGesture.TryParse(supplied ? raw : fallback.ToString(), out var next);
                var kind = !valid ? ShortcutChangeKind.InvalidGesture :
                    validation.Issues.ContainsKey(id) ? ShortcutChangeKind.Conflict :
                    _current[id] == next ? ShortcutChangeKind.Unchanged :
                    supplied ? ShortcutChangeKind.Changed : ShortcutChangeKind.RestoredDefault;
                changes.Add(new(id, _current[id].ToString(), valid ? next.ToString() : raw, kind));
            }
            foreach (var (id, raw) in profile.Shortcuts)
                if (!_defaults.ContainsKey(id))
                    changes.Add(new(id, null, raw, ShortcutChangeKind.UnknownCommand));
            return new(_identity, _revision, profile, changes.AsReadOnly(), validation);
        }
    }

    /// <inheritdoc/>
    public ShortcutProfileResult TryApply(ShortcutImportPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        if (preview.Owner != _identity) return Invalid("Preview belongs to a different service.");
        if (!preview.Validation.Success || preview.Profile is null) return preview.Validation;
        return Apply(preview.Profile.Shortcuts, true, true, preview.Revision);
    }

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

    private ShortcutProfileResult Apply(IReadOnlyDictionary<string, string> mappings, bool replace, bool commit, long? expected = null)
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
            if (expected.HasValue && expected.Value != _revision)
                return Invalid("Bindings changed. Preview again before importing.");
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
            if (changed.Count > 0) Interlocked.Increment(ref _revision);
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
