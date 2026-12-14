namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class HandlerRegistrationToken : IDisposable
{
    private KeyHandlerService? _owner;
    private readonly long _registrationId;

    public HandlerRegistrationToken(KeyHandlerService owner, long registrationId)
    {
        _owner = owner;
        _registrationId = registrationId;
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _owner, null)?.UnregisterHandler(_registrationId);
    }
}
