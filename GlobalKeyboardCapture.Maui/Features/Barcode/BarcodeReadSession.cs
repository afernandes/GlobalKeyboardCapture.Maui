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
    private readonly ScannerSelection _selection;
    private readonly KeyboardDeviceFilter _filter;
    private readonly IKeyboardDeviceService? _devices;
    private readonly Channel<BarcodeReadResult> _channel;
    private readonly ReaderScanHistory? _history;
    private readonly bool _single;
    private IDisposable? _registration;
    private CancellationTokenRegistration _window;
    private int _terminal = -1;

    internal BarcodeReadSession(ProfileSnapshot[] profiles, int capacity, bool single,
        IKeyboardCaptureScope? scope, KeyboardDeviceFilter filter, IKeyboardDeviceService? devices, ReaderScanHistory? history = null)
    {
        _history = history;
        _scope = scope;
        _filter = filter;
        _selection = new ScannerSelection(filter, scope, profiles);
        _windowId = _selection.WindowId;
        _devices = devices;
        _single = single;
        _channel = Channel.CreateBounded<BarcodeReadResult>(new BoundedChannelOptions(capacity)
        {
            SingleReader = true,
            AllowSynchronousContinuations = false,
            FullMode = BoundedChannelFullMode.Wait
        });
        _handler = new BarcodeHandler(profiles, null, singleOutcome: true, history);
        _handler.ScanCompleted += (_, scan) => Offer(new BarcodeReadResult(BarcodeReadStatus.Success, scan));
        _handler.ScanRejected += (_, rejection) =>
        {
            // Idle-session expiration is diagnostic. The reader has its own deadline.
            if (rejection.Reason != ScanRejectionReason.Timeout)
                Offer(new BarcodeReadResult(BarcodeReadStatus.Rejected, rejection: rejection));
        };
        _handler.OnReset = () => End(_scope is { IsEnabled: false }
            ? BarcodeReadStatus.ScopeEnded : BarcodeReadStatus.Unavailable);
    }

    internal void Observe(EventHandler<ScannerProgress> progress) => _handler.ProgressChanged += progress;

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
        _history?.Disconnect(device);
        if (!_selection.IsLastDevice(device, _devices!.Devices)) return;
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
