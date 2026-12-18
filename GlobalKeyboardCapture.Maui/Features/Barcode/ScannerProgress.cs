namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>Content-free progress for one device session.</summary>
/// <param name="Stage">Current frame stage.</param>
/// <param name="CharacterCount">Largest active payload length or completed raw length.</param>
/// <param name="DeviceId">Source identifier if known.</param>
/// <param name="WindowId">Source window if available.</param>
public sealed record ScannerProgress(ScannerStage Stage, int CharacterCount, int? DeviceId, long WindowId);
