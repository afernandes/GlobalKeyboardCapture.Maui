using System.Threading.Channels;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class BarcodeReadSession : IDisposable
{
    private readonly object _gate = new();
    private readonly BarcodeHandler _handler;
    private readonly IKeyboardCaptureScope? _scope;
    private readonly long? _windowId;
    private readonly int? _deviceId;
    private readonly string? _descriptor;
    private readonly KeyboardDeviceFilter _filter;
    private readonly IKeyboardDeviceService? _devices;
    private readonly Channel<BarcodeReadResult> _channel;
    private readonly bool _single;
    private IDisposable? _registration;
    private CancellationTokenRegistration _window;
    private int _terminal = -1;

    internal BarcodeReadSession(ProfileSnapshot[] profiles, int capacity, bool single,
        IKeyboardCaptureScope? scope, KeyboardDeviceFilter filter, IKeyboardDeviceService? devices)
    {
        _scope = scope;
        _filter = filter;
        _windowId = filter.WindowId;
        _deviceId = filter.DeviceId;
        _descriptor = filter.Descriptor;
        for (var current = scope; current is not null; current = (current as CaptureScope)?.Parent)
        {
            _windowId ??= current.DeviceFilter?.WindowId;
            _deviceId ??= current.DeviceFilter?.DeviceId;
            _descriptor ??= current.DeviceFilter?.Descriptor;
        }
        _devices = devices;
        _single = single;
        _channel = Channel.CreateBounded<BarcodeReadResult>(new BoundedChannelOptions(capacity)
        {
            SingleReader = true,
            AllowSynchronousContinuations = false,
            FullMode = BoundedChannelFullMode.Wait
        });
        _handler = new BarcodeHandler(profiles, null) { ReadOutcome = Offer };
        _handler.OnReset = () => End(_scope is { IsEnabled: false }
            ? BarcodeReadStatus.ScopeEnded : BarcodeReadStatus.Unavailable);
    }

    internal ChannelReader<BarcodeReadResult> Queue => _channel.Reader;
    internal BarcodeReadStatus? Terminal
    {
        get
        {
            var status = Volatile.Read(ref _terminal);
            return status < 0 ? null : (BarcodeReadStatus)status;
        }
    }

    internal void Start(IKeyHandlerService service)
    {
        if (Terminal.HasValue) return;
        if (_scope is { IsEnabled: false }) { End(BarcodeReadStatus.ScopeEnded); return; }
        if (!service.IsCapturing) { End(BarcodeReadStatus.Unavailable); return; }
        if (_devices is not null) _devices.DeviceDisconnected += Disconnected;
        try
        {
            if (service is KeyHandlerService owner)
            {
                var windowId = _windowId ?? 0;
                _window = owner.InputLifetime(windowId).Register(() => End(BarcodeReadStatus.Unavailable));
            }
            if (Terminal.HasValue) return;
            var token = _scope?.RegisterHandler(_handler, _filter) ?? service.RegisterHandler(_handler, _filter);
            if (_scope is { IsEnabled: false }) End(BarcodeReadStatus.ScopeEnded);
            lock (_gate)
            {
                if (!Terminal.HasValue) { _registration = token; return; }
            }
            token.Dispose();
        }
        catch (ObjectDisposedException)
        {
            End(_scope is { IsEnabled: false } ? BarcodeReadStatus.ScopeEnded : BarcodeReadStatus.Unavailable);
        }
    }

    private void Disconnected(object? sender, KeyboardDeviceInfo device)
    {
        var selection = _deviceId;
        var descriptor = _descriptor;
        if (selection is null && descriptor is null) return;
        if (selection.HasValue && selection != device.Id) return;
        if (descriptor is not null && !string.Equals(device.Descriptor, descriptor, StringComparison.OrdinalIgnoreCase)) return;
        End(BarcodeReadStatus.DeviceDisconnected);
    }

    private void Offer(BarcodeReadResult result)
    {
        BarcodeReadStatus status;
        lock (_gate)
        {
            if (Terminal.HasValue) return;
            var accepted = _channel.Writer.TryWrite(result);
            if (accepted && !_single) return;
            status = accepted ? result.Status : BarcodeReadStatus.Overflow;
            Volatile.Write(ref _terminal, (int)status);
            _channel.Writer.TryComplete();
        }
        Release();
    }

    internal void End(BarcodeReadStatus status)
    {
        lock (_gate)
        {
            if (Terminal.HasValue) return;
            Volatile.Write(ref _terminal, (int)status);
            _channel.Writer.TryComplete();
        }
        Release();
    }

    private void Release() => Interlocked.Exchange(ref _registration, null)?.Dispose();

    public void Dispose()
    {
        End(BarcodeReadStatus.Canceled);
        Release();
        _window.Dispose();
        if (_devices is not null) _devices.DeviceDisconnected -= Disconnected;
        _handler.Dispose();
    }
}
