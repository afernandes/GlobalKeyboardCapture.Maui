namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class BatchRegistrationToken(KeyHandlerService owner, HandlerRegistration[] registrations) : IDisposable
{
    private KeyHandlerService? _service = owner;

    public void Dispose() => Interlocked.Exchange(ref _service, null)?.RemoveBatch(registrations);
}
