namespace GlobalKeyboardCapture.Maui.Handlers;

internal enum ScannerPhase
{
    Idle,
    Receiving,
    MatchingDelimiter,
    Resolving,
    WaitingExtension,
    OptionalTerminator,
    Overflow
}
