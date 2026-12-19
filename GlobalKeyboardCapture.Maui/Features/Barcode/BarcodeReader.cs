using System.Runtime.CompilerServices;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>Starts isolated scanner sessions. A reader allows one active operation at a time.</summary>
public sealed class BarcodeReader
{
    private readonly IKeyHandlerService _service;
    private readonly ProfileSnapshot[] _profiles;
    private readonly IKeyboardDeviceService? _devices;
    private readonly IKeyboardCaptureScope? _scope;
    private readonly KeyboardDeviceFilter _filter;
    private int _busy;
    private readonly ReaderScanHistory? _history;

    /// <summary>Forgets retained codes for every origin of this reader when reader history is enabled.</summary>
    public void ClearDuplicateHistory() => _history?.Clear();

    /// <summary>Optional content-free progress for the current operation.</summary>
    public event EventHandler<ScannerProgress>? ProgressChanged;

    /// <summary>Captures immutable scanner settings and optional scope and device selection.</summary>
    public BarcodeReader(IKeyHandlerService service, KeyHandlerOptions options,
        IKeyboardDeviceService? devices = null, IKeyboardCaptureScope? scope = null,
        KeyboardDeviceFilter? filter = null)
        : this(service, ProfileSnapshot.Compile(options), devices, scope, filter)
    {
    }

    internal BarcodeReader(IKeyHandlerService service, ProfileSnapshot[] profiles,
        IKeyboardDeviceService? devices, IKeyboardCaptureScope? scope, KeyboardDeviceFilter? filter)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        if (scope is CaptureScope builtIn && !ReferenceEquals(builtIn.Owner, service))
            throw new ArgumentException("The scope belongs to another capture service.", nameof(scope));
        _profiles = profiles;
        if (profiles[0].HistoryLifetime == DuplicateHistoryLifetime.Reader &&
            profiles[0].Duplicates != DuplicateScanPolicy.Allow) _history = new();
        _devices = devices;
        _scope = scope;
        _filter = filter ?? new KeyboardDeviceFilter();
    }

    /// <summary>Waits for one accepted or rejected frame, or returns a terminal outcome.</summary>
    public async Task<BarcodeReadResult> ReadAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        using var deadline = new CancellationTokenSource(timeout);
        await foreach (var result in Listen(1, true, deadline.Token, cancellationToken).ConfigureAwait(false))
            return result;
        throw new InvalidOperationException("Missing scanner outcome.");
    }

    /// <summary>Streams frames in arrival order. Overflow ends the stream after all accepted items.</summary>
    public IAsyncEnumerable<BarcodeReadResult> ReadAllAsync(CancellationToken cancellationToken = default, int capacity = 64)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        return Listen(capacity, false, default, cancellationToken);
    }

    private async IAsyncEnumerable<BarcodeReadResult> Listen(int capacity, bool single,
        CancellationToken deadline, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0)
            throw new InvalidOperationException("A scanner read is already active.");
        try
        {
            using var session = new BarcodeReadSession(_profiles, capacity, single, _scope, _filter, _devices, _history);
            if (ProgressChanged is { } progress) session.Observe(progress);
            using var canceled = cancellationToken.Register(() => session.End(BarcodeReadStatus.Canceled));
            using var expired = deadline.Register(() => session.End(BarcodeReadStatus.Timeout));
            session.Start(_service);
            while (await session.Queue.WaitToReadAsync().ConfigureAwait(false))
            {
                while (session.Queue.TryRead(out var frame))
                {
                    if (session.Terminal is BarcodeReadStatus.Canceled or BarcodeReadStatus.ScopeEnded
                        or BarcodeReadStatus.Unavailable) break;
                    yield return frame;
                    if (single) yield break;
                }
                if (session.Terminal is BarcodeReadStatus.Canceled or BarcodeReadStatus.ScopeEnded
                    or BarcodeReadStatus.Unavailable) break;
            }
            if (session.Terminal is { } status) yield return new BarcodeReadResult(status);
        }
        finally { Volatile.Write(ref _busy, 0); }
    }
}
