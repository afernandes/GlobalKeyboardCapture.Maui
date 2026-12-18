namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class ShortcutChanges(IReadOnlySet<string> ids) : EventArgs
{
    internal IReadOnlySet<string> Ids { get; } = ids;
}
