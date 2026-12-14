namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed record PendingCompletionState(
    KeySequenceHandler Owner,
    SequenceRegistration Registration,
    long Generation);
