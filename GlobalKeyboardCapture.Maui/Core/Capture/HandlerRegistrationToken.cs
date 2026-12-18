namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class HandlerRegistrationToken : IDisposable
{
    internal static readonly IDisposable Unowned = new HandlerRegistrationToken();
    private HandlerRegistrationToken() { }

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
