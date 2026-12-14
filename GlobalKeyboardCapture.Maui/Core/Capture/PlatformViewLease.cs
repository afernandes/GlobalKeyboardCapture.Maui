namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class PlatformViewLease : IDisposable
{
    private KeyHandlerService? _owner;
    private readonly object _platformView;
    private readonly long _registrationId;

    public PlatformViewLease(KeyHandlerService owner, object platformView, long registrationId)
    {
        _owner = owner;
        _platformView = platformView;
        _registrationId = registrationId;
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _owner, null)?.ReleasePlatformView(_platformView, _registrationId);
    }
}
