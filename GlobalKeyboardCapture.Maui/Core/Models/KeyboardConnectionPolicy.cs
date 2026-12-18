namespace GlobalKeyboardCapture.Maui.Core.Models;

/// <summary>Controls continuity between independent observations.</summary>
public enum KeyboardConnectionPolicy
{
    /// <summary>Follow the native ID across reconnects.</summary>
    FollowDeviceId,
    /// <summary>Require matching device and connection generation where available.</summary>
    RequireSameConnection,
    /// <summary>Allow a matching non-empty descriptor on a new connection.</summary>
    AllowMatchingDescriptor
}
