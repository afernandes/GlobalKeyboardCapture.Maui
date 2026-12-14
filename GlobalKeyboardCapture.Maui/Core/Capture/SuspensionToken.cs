namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class SuspensionToken : IDisposable
{
    private KeyHandlerService? _owner;
    private readonly long _suspensionId;

    public SuspensionToken(KeyHandlerService owner, long suspensionId)
    {
        _owner = owner;
        _suspensionId = suspensionId;
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _owner, null)?.ResumeCapture(_suspensionId);
    }
}
