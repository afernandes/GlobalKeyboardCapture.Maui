namespace GlobalKeyboardCapture.Maui.Core.Models;

/// <summary>One sequence cursor and its last contributing origin.</summary>
/// <param name="Progress">Detached progress.</param>
/// <param name="Platform">Origin platform.</param>
/// <param name="WindowId">Local window identifier.</param>
/// <param name="DeviceId">Local device identifier when supplied.</param>
/// <param name="ConnectionId">Connection generation when supplied.</param>
public sealed record SequenceSourceProgress(KeySequenceProgress Progress, KeyboardPlatform Platform,
    long WindowId, int? DeviceId, long ConnectionId);
