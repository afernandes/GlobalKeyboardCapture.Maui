using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

internal sealed class KeyboardDeviceRegistry : IKeyboardDeviceService
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, KeyboardDeviceInfo> _devices = new();
    private long _connection;

    public bool IsSupported { get; internal set; }
    public IReadOnlyList<KeyboardDeviceInfo> Devices => _devices.Values.ToArray();
    public event EventHandler<KeyboardDeviceInfo>? DeviceConnected;
    public event EventHandler<KeyboardDeviceInfo>? DeviceDisconnected;
    public event EventHandler<KeyboardDeviceInfo>? DeviceChanged;

    internal KeyboardDeviceInfo? Find(int id) => _devices.GetValueOrDefault(id);

    internal void Update(KeyboardDeviceInfo device)
    {
        var previous = Find(device.Id);
        if (previous is not null && !StringComparer.OrdinalIgnoreCase.Equals(previous.Descriptor, device.Descriptor))
        {
            Remove(device.Id);
            previous = null;
        }
        var current = device with { ConnectionId = previous?.ConnectionId ?? Interlocked.Increment(ref _connection) };
        if (previous == current) return;
        _devices[current.Id] = current;
        Notify(previous is null ? DeviceConnected : DeviceChanged, current);
    }

    internal void Remove(int id)
    {
        if (_devices.TryRemove(id, out var device)) Notify(DeviceDisconnected, device);
    }

    private void Notify(EventHandler<KeyboardDeviceInfo>? handlers, KeyboardDeviceInfo device)
    {
        if (handlers is null) return;
        foreach (EventHandler<KeyboardDeviceInfo> handler in handlers.GetInvocationList())
        {
            try { handler(this, device); }
            catch (Exception error) { System.Diagnostics.Debug.WriteLine(error.GetType().Name); }
        }
    }
}
