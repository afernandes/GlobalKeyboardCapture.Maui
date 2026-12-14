namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class SequenceRegistrationToken : IDisposable
{
    private KeySequenceHandler? _owner;
    private readonly string _key;
    private readonly long _registrationId;

    public SequenceRegistrationToken(KeySequenceHandler owner, string key, long registrationId)
    {
        _owner = owner;
        _key = key;
        _registrationId = registrationId;
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _owner, null)?.UnregisterSequence(_key, _registrationId);
    }
}
