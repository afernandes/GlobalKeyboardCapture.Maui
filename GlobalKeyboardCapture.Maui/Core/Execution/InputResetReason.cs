namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Cause of a contextual reset.</summary>
public enum InputResetReason
{
    /// <summary>Capture has been suspended.</summary>
    Suspension,
    /// <summary>The registration or owning scope was removed.</summary>
    Removal,
    /// <summary>A scope or one of its parents was disabled.</summary>
    ScopeDisabled,
    /// <summary>A matching exclusive or bubbling route changed.</summary>
    RouteChanged,
    /// <summary>Input from this origin was excluded by focus policy.</summary>
    FocusChanged,
    /// <summary>The source device was disconnected.</summary>
    DeviceDisconnected
}
