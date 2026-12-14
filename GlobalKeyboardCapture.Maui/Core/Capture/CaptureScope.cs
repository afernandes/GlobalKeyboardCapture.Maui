using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class CaptureScope : IKeyboardCaptureScope
{
    private readonly object _scopeLock = new();
    private readonly KeyHandlerService _owner;
    private int _isEnabled;
    private bool _isDisposed;

    public CaptureScope(
        KeyHandlerService owner,
        string? name,
        bool isEnabled,
        KeyboardDeviceFilter? deviceFilter)
    {
        _owner = owner;
        Name = name;
        DeviceFilter = deviceFilter;
        _isEnabled = isEnabled ? 1 : 0;
    }

    public string? Name { get; }

    public KeyboardDeviceFilter? DeviceFilter { get; }

    public bool IsEnabled
    {
        get => Volatile.Read(ref _isEnabled) != 0;
        set
        {
            lock (_scopeLock)
            {
                ThrowIfDisposed();
                Volatile.Write(ref _isEnabled, value ? 1 : 0);
            }
            if (!value) _owner.ResetScope(this);
        }
    }

    public IDisposable RegisterHandler(IKeyHandler handler, int priority = 0)
        => RegisterHandlerCore(handler, priority, deviceFilter: null);

    public IDisposable RegisterHandler(
        IKeyHandler handler,
        KeyboardDeviceFilter deviceFilter,
        int priority = 0)
    {
        ArgumentNullException.ThrowIfNull(deviceFilter);
        return RegisterHandlerCore(handler, priority, deviceFilter);
    }

    private IDisposable RegisterHandlerCore(
        IKeyHandler handler,
        int priority,
        KeyboardDeviceFilter? deviceFilter)
    {
        lock (_scopeLock)
        {
            ThrowIfDisposed();
            var registration = _owner.RegisterHandler(handler, priority, this, deviceFilter);
            return registration;
        }
    }

    public void Dispose()
    {
        lock (_scopeLock)
        {
            if (_isDisposed) return;
            _isDisposed = true;
            Volatile.Write(ref _isEnabled, 0);
        }

        _owner.RemoveScope(this);
    }

    private void ThrowIfDisposed()
    {
        if (_isDisposed)
            throw new ObjectDisposedException(nameof(IKeyboardCaptureScope));
    }
}
