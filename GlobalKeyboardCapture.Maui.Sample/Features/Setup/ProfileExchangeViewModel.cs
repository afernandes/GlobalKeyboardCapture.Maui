using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Sample;

public sealed class ProfileExchangeViewModel : BindableObject
{
    private ShortcutImportPreview? _preview;
    public string Json
    {
        get;
        set
        {
            field = value;
            _preview = null;
            Message = "";
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanImport));
        }
    } = "";

    public bool CanImport => _preview != null;
    public Command Preview { get; }
    public string Message { get; private set { field = value; OnPropertyChanged(); } } = "";
    public Command Export { get; }
    public Command Import { get; }

    public ProfileExchangeViewModel(IKeyboardShortcutProfiles profiles, IKeyboardProfileImport imports,
        IKeyboardBindingCatalog catalog, Func<KeyboardDeviceFilter?> filter, Func<string> selected,
        Action<KeyboardShortcutProfile> applied)
    {
        Export = new Command(() =>
        {
            Json = KeyboardShortcutJson.Serialize(profiles.ExportProfile(selected(), selected()));
            Message = "Copy this profile to keep it outside this session.";
        });
        bool HasConflict(ShortcutImportPreview preview)
        {
            var replacing = preview.Changes.Select(c => c.CommandId).ToHashSet(StringComparer.Ordinal);
            var origin = filter();
            foreach (var change in preview.Changes)
            {
                var binding = new KeyBinding(KeyGesture.Parse(change.Proposed!));
                if (catalog.FindBindings(binding, origin).Any(item =>
                    item.ShortcutId is null || !replacing.Contains(item.ShortcutId)))
                {
                    Message = $"{change.Proposed} is already in use outside this profile.";
                    return true;
                }
            }
            return false;
        }

        Preview = new Command(() =>
        {
            _preview = null;
            var candidate = imports.PreviewImport(Json);
            if (candidate.Profile?.Id != selected())
                Message = $"Use a valid JSON profile with id {selected()}.";
            else
            {
                Message = string.Join(Environment.NewLine, candidate.Changes.Select(change =>
                    $"{change.CommandId} {change.Current} → {change.Proposed} ({change.Kind})"));
                if (candidate.Validation.Success && !HasConflict(candidate))
                    _preview = candidate;
            }
            OnPropertyChanged(nameof(CanImport));
        });
        Import = new Command(() =>
        {
            if (_preview is not { Profile: { } profile } preview) return;
            _preview = null;
            OnPropertyChanged(nameof(CanImport));
            if (profile.Id != selected() || HasConflict(preview)) return;
            if (!imports.TryApply(preview).Success)
            {
                Message = "Bindings changed. Preview the profile again.";
                return;
            }
            applied(profile);
            Message = $"Imported {profile.Id}.";
        });
    }

    internal void Clear() => Json = "";
}
