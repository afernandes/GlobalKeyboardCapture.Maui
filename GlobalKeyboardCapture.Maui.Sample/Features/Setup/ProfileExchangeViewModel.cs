using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Sample;

public sealed class ProfileExchangeViewModel : BindableObject
{
    public string Json { get; set { field = value; OnPropertyChanged(); } } = "";
    public string Message { get; private set { field = value; OnPropertyChanged(); } } = "";
    public Command Export { get; }
    public Command Import { get; }

    public ProfileExchangeViewModel(IKeyboardShortcutProfiles profiles, Func<string> selected,
        Action<KeyboardShortcutProfile> applied)
    {
        Export = new Command(() =>
        {
            Json = KeyboardShortcutJson.Serialize(profiles.ExportProfile(selected(), selected()));
            Message = "Copy this profile to keep it outside this session.";
        });
        Import = new Command(() =>
        {
            if (!KeyboardShortcutJson.TryDeserialize(Json, out var profile) || profile.Id != selected())
            {
                Message = $"Use a valid JSON profile with id {selected()}.";
                return;
            }
            var result = profiles.TryActivate(profile);
            if (!result.Success)
            {
                Message = string.Join(" · ", result.Issues.Select(pair => $"{pair.Key} {pair.Value}"));
                return;
            }
            applied(profile);
            Message = $"Imported {profile.Id}.";
        });
    }

    internal void Clear() => Json = Message = "";
}
