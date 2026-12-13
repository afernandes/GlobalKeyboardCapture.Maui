namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Provides detached capture status without registration or lifetime controls.</summary>
public interface IKeyboardCaptureStateProvider
{
    /// <summary>Gets enabled state, attached views and declared capabilities, not proof of hardware delivery.</summary>
    KeyboardCaptureState CaptureState { get; }
}
