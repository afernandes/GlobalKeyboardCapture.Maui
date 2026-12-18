using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>Captured gesture and physical location when available.</summary>
/// <param name="Status">Terminal status.</param>
/// <param name="Gesture">Normalized key on success.</param>
/// <param name="Location">Physical key location, when supplied by the platform.</param>
public sealed record GestureCaptureResult(GestureCaptureStatus Status, KeyGesture? Gesture = null, KeyLocation Location = default);
