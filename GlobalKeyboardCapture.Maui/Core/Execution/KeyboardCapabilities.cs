namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Conservative adapter capabilities, not a hardware validation result.</summary>
public sealed record KeyboardCapabilities
{
    /// <summary>Whether synchronous handlers can stop native propagation.</summary>
    public bool CanSuppressNativeInput { get; init; }
    /// <summary>Whether independent physical device identifiers are available.</summary>
    public bool HasDeviceIdentity { get; init; }
    /// <summary>Whether the adapter obtains text from the operating-system layout.</summary>
    public bool HasNativeText { get; init; }
    /// <summary>Whether this platform offers true OS-global hotkeys.</summary>
    public bool HasGlobalHotkeys { get; init; }
    /// <summary>Highest supported function-key number, or zero when unknown.</summary>
    public int MaximumFunctionKey { get; init; }
}
