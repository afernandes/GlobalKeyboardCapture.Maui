namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>A detached service status snapshot. Attachment does not prove physical input delivery.</summary>
public sealed record KeyboardCaptureState
{
    /// <summary>Whether the service remains enabled and unsuspended.</summary>
    public bool IsEnabled { get; init; }
    /// <summary>Number of attached platform views.</summary>
    public int AttachedViews { get; init; }
    /// <summary>Whether enabled capture has an attached view.</summary>
    public bool IsCapturing => IsEnabled && AttachedViews > 0;
    /// <summary>Adapter capability declarations.</summary>
    public KeyboardCapabilities Capabilities { get; init; } = new();
}
