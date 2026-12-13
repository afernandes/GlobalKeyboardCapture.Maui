namespace GlobalKeyboardCapture.Maui.Core.Execution;

internal sealed class KeyboardRegistrationToken(Action remove) : IDisposable
{
    private Action? _remove = remove;
    public void Dispose() => Interlocked.Exchange(ref _remove, null)?.Invoke();
}
