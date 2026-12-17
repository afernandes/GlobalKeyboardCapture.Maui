using GlobalKeyboardCapture.Maui.Generated;

namespace GlobalKeyboardCapture.Maui.Tests.TestDoubles;

internal partial class ShortcutTarget
{
    public int Count { get; private set; }

    [KeyboardShortcut("Ctrl+Return")]
    private void Save() => Count++;

    [KeyboardShortcut("F9")]
    private Task LoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Count++;
        return Task.CompletedTask;
    }
}
