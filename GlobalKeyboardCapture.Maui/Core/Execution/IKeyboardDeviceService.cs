using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Physical keyboard inventory when supported by the platform.</summary>
public interface IKeyboardDeviceService
{
    /// <summary>Whether the adapter can enumerate and monitor keyboards.</summary>
    bool IsSupported { get; }

    /// <summary>Snapshot of currently known keyboards.</summary>
    IReadOnlyList<KeyboardDeviceInfo> Devices { get; }

    /// <summary>Raised for a new keyboard connection.</summary>
    event EventHandler<KeyboardDeviceInfo>? DeviceConnected;

    /// <summary>Raised when a keyboard disappears.</summary>
    event EventHandler<KeyboardDeviceInfo>? DeviceDisconnected;

    /// <summary>Raised when metadata changes on an existing connection.</summary>
    event EventHandler<KeyboardDeviceInfo>? DeviceChanged;
}
