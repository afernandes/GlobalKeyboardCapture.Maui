using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class CaptureScope : IKeyboardCaptureScope
{
    private readonly object _scopeLock = new();
    private readonly KeyHandlerService _owner;
    private int _isEnabled;
    private bool _isDisposed;
    private readonly List<CaptureScope> _children = [];
    internal KeyHandlerService Owner => _owner;
    internal CaptureScope? Parent { get; }
    internal CaptureScopeMode Mode { get; }

    internal bool IsWithin(CaptureScope ancestor)
    {
        for (var current = this; current is not null; current = current.Parent)
            if (current == ancestor) return true;
        return false;
    }

    internal Func<KeyEventArgs, bool>? ConnectionMatches { get; set; }

    internal bool Matches(KeyEventArgs key)
    {
        for (var current = this; current is not null; current = current.Parent)
            if (current.DeviceFilter?.Matches(key) == false || current.ConnectionMatches?.Invoke(key) == false) return false;
        return true;
    }

    internal CaptureScope CreateChild(string name, CaptureScopeMode mode, KeyboardDeviceFilter? filter)
    {
        CaptureScope child;
        lock (_scopeLock)
        {
            ThrowIfDisposed();
            child = new CaptureScope(_owner, name, mode != CaptureScopeMode.Disabled, filter, this, mode);
            _owner.TrackChild(child);
            _children.Add(child);
        }
        _owner.RefreshRoutes();
        return child;
    }

    public CaptureScope(
        KeyHandlerService owner,
        string? name,
        bool isEnabled,
        KeyboardDeviceFilter? deviceFilter,
        CaptureScope? parent = null,
        CaptureScopeMode mode = CaptureScopeMode.Shared)
    {
        Parent = parent;
        Mode = mode;
        _owner = owner;
        Name = name;
        DeviceFilter = deviceFilter;
        _isEnabled = isEnabled ? 1 : 0;
    }

    public string? Name { get; }

    public KeyboardDeviceFilter? DeviceFilter { get; }

    public bool IsEnabled
    {
        get
        {
            for (var current = this; current is not null; current = current.Parent)
                if (Volatile.Read(ref current._isEnabled) == 0) return false;
            return true;
        }
        set
        {
            lock (_scopeLock)
            {
                ThrowIfDisposed();
                if ((_isEnabled != 0) == value) return;
                Volatile.Write(ref _isEnabled, value ? 1 : 0);
            }
            _owner.RefreshRoutes();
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

    internal IDisposable RegisterBatch(KeyboardRegistrationBatch batch)
    {
        lock (_scopeLock)
        {
            ThrowIfDisposed();
            return _owner.RegisterBatch(this, batch);
        }
    }

    public void Dispose()
    {
        CaptureScope[] children;
        lock (_scopeLock)
        {
            if (_isDisposed) return;
            _isDisposed = true;
            children = _children.ToArray();
            _children.Clear();
            Volatile.Write(ref _isEnabled, 0);
        }

        if (Parent is not null)
        {
            lock (Parent._scopeLock) Parent._children.Remove(this);
        }
        foreach (var child in children) child.Dispose();
        _owner.RemoveScope(this);
    }

    private void ThrowIfDisposed()
    {
        if (_isDisposed)
            throw new ObjectDisposedException(nameof(IKeyboardCaptureScope));
    }
}
