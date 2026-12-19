using System.Runtime.CompilerServices;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>Decodes framed keyboard-wedge input using configured scanner profiles.</summary>
public sealed class BarcodeHandler : IKeyHandler, IDisposable, IContextualResettableKeyHandler
{
    /// <summary>Gets the callback error reporter. Scan events remain synchronous.</summary>
    public KeyboardActionDispatcher Execution { get; init; } = new();

    /// <inheritdoc/>
    public void ResetInput()
    {
        lock (_stateLock) ResetAll();
        OnReset?.Invoke();
    }

    internal event Action<ScanRejectionReason?>? FrameObserved;
    internal Action? OnReset { get; set; }

    void IContextualResettableKeyHandler.ResetInput(KeyboardInputContext context)
    {
        if (context.Reason == InputResetReason.Suspension) _history?.Clear();
        InterruptMatching(context.Matches);
        if (context.Reason is not (InputResetReason.RouteChanged or InputResetReason.FocusChanged or InputResetReason.DeviceDisconnected)) OnReset?.Invoke();
    }

    private void InterruptMatching(Func<KeyEventArgs, bool> matches)
    {
        List<ScannerProgress>? interrupted = ProgressChanged is null ? null : [];
        lock (_stateLock)
        {
            _generation++;
            _sessions.RemoveMatching(matches, interrupted);
        }
        if (interrupted is not null)
            foreach (var item in interrupted) Report(item);
    }

    /// <summary>Optional content-free scanner progress, delivered outside the state lock.</summary>
    public event EventHandler<ScannerProgress>? ProgressChanged;

    private void Report(ScannerProgress progress)
    {
        if (ProgressChanged is not { } handlers) return;
        foreach (EventHandler<ScannerProgress> handler in handlers.GetInvocationList())
            Execution.Invoke(() => handler(this, progress), "ScannerProgress");
    }

    private readonly ProfileSnapshot[] _profiles;
    private readonly object _stateLock = new();
    private bool _recognizing;
    private long _generation;
    private readonly ReaderScanHistory? _history;

    /// <summary>Reports a final rejected frame once, excluding failed alternatives of a successful scan.</summary>
    public event EventHandler<ScanRejection>? FrameRejected;

    private void BeginRecognition()
    {
        if (_recognizing)
            throw new InvalidOperationException("Content validators and transformations cannot reenter the scanner.");
        _recognizing = true;
    }
    private readonly BarcodeSessionRegistry _sessions;
    private readonly BarcodeRecognizer _recognizer;
    private bool _isDisposed;
    private bool _publishing;
    private Queue<ScanBatch>? _notifications;

    /// <summary>Raised outside the state lock for rejected frames. No payload is exposed.</summary>
    public event EventHandler<ScanRejection>? ScanRejected;

    /// <summary>Raised with the decoded value when a configured profile accepts a scan.</summary>
    public event EventHandler<string>? BarcodeScanned;

    /// <summary>Raised with decoded value, profile, timing, and device metadata.</summary>
    public event EventHandler<BarcodeScanResult>? ScanCompleted;

    /// <summary>Creates a barcode handler from an immutable snapshot of scanner options.</summary>
    /// <param name="options">Scanner profiles or legacy scanner settings.</param>
    /// <param name="timeProvider">An optional clock used for timing and tests.</param>
    public BarcodeHandler(KeyHandlerOptions options, TimeProvider? timeProvider = null)
        : this(ProfileSnapshot.Compile(options), timeProvider)
    {
    }

    internal BarcodeHandler(ProfileSnapshot[] profiles, TimeProvider? timeProvider, bool singleOutcome = false, ReaderScanHistory? history = null)
    {
        _profiles = profiles;
        var clock = timeProvider ?? TimeProvider.System;
        _history = history;
        _sessions = new BarcodeSessionRegistry(profiles, clock, history);
        _recognizer = new BarcodeRecognizer(clock, _sessions, new ScannerProfileArbitrator(profiles[0].Policy, clock, Expire), singleOutcome);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ShouldHandle(KeyEventArgs key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.EventType != KeyboardEventType.KeyDown || key.ControlKey || key.AltKey || key.WindowsKey)
            return false;

        if (key.Character.HasValue || !string.IsNullOrEmpty(key.Text) || key.Key == KeyboardKey.Space)
            return true;

        var logicalKey = key.Key;
        for (var i = 0; i < _profiles.Length; i++)
        {
            if (_profiles[i].TerminatorKeys.Contains(logicalKey))
                return true;
        }

        return false;
    }

    /// <inheritdoc/>
    public void HandleKey(KeyEventArgs key)
    {
        ArgumentNullException.ThrowIfNull(key);
        ScanBatch batch;
        lock (_stateLock)
        {
            ThrowIfDisposed();
            BeginRecognition();
            try
            {
                batch = _recognizer.Process(key, ScanRejected is not null || FrameRejected is not null || FrameObserved is not null || ProgressChanged is not null, ProgressChanged is not null);
            }
            finally { _recognizing = false; }
            if (batch.Accepted) key.Handled = true;
            batch.Generation = _generation;
            if (!BeginPublish(batch)) return;
        }
        Drain(batch);
    }

    private void Expire(PendingBoundary pending)
    {
        var batch = new ScanBatch();
        lock (_stateLock)
        {
            if (_isDisposed || pending.Frame.Pending != pending) return;
            if (pending.Frame.States[0].Lifetime.IsCancellationRequested)
            {
                pending.Frame.Reset();
                return;
            }
            if (!pending.Due()) return;
            BeginRecognition();
            try
            {
                _recognizer.Expire(pending, ScanRejected is not null || FrameRejected is not null || FrameObserved is not null || ProgressChanged is not null, ref batch);
                if (ProgressChanged is not null) batch.Progress = pending.Frame.Progress();
            }
            finally { _recognizing = false; }
            batch.Generation = _generation;
            if (!BeginPublish(batch)) return;
        }
        Drain(batch);
    }

    private bool BeginPublish(ScanBatch batch)
    {
        if (batch.Count == 0 && batch.Progress is null) return false;
        if (_publishing)
        {
            (_notifications ??= new()).Enqueue(batch);
            return false;
        }
        _publishing = true;
        return true;
    }

    private void Drain(ScanBatch batch)
    {
        while (true)
        {
            Publish(batch);
            lock (_stateLock)
            {
                if (_notifications is not null && _notifications.TryDequeue(out batch)) continue;
                _publishing = false;
                return;
            }
        }
    }

    private void Publish(ScanBatch batch)
    {
        for (var i = 0; i < batch.Count; i++)
        {
            if (batch[i].Scan is { } scan)
            {
                FrameObserved?.Invoke(null);
                OnScanCompleted(scan);
                if (ProgressChanged is not null)
                    Report(new(ScannerStage.Completed, scan.CharacterCount, scan.Device?.Id, scan.WindowId));
            }
            else if (batch[i].Rejection is { } rejection)
            {
                if (!batch[i].CandidateOnly)
                {
                    FrameObserved?.Invoke(rejection.Reason);
                    if (FrameRejected is { } final)
                        foreach (EventHandler<ScanRejection> observer in final.GetInvocationList())
                            Execution.Invoke(() => observer(this, rejection), "FrameRejected");
                }
                if (!batch[i].CandidateOnly && ProgressChanged is not null)
                    Report(new(rejection.Reason == ScanRejectionReason.Timeout ? ScannerStage.Expired : ScannerStage.Rejected,
                        0, null, rejection.WindowId));
                if (ScanRejected is not { } observers) continue;
                foreach (EventHandler<ScanRejection> observer in observers.GetInvocationList())
                    Execution.Invoke(() => observer(this, rejection), "ScanRejected");
            }
        }
        if (batch.Generation == Volatile.Read(ref _generation) && batch.Progress is { } progress) Report(progress);
    }

    private void OnScanCompleted(BarcodeScanResult result)
    {
        if (BarcodeScanned is { } values)
            foreach (EventHandler<string> handler in values.GetInvocationList())
                Execution.Invoke(() => handler(this, result.Value), "BarcodeScanned");
        if (ScanCompleted is { } scans)
            foreach (EventHandler<BarcodeScanResult> handler in scans.GetInvocationList())
                Execution.Invoke(() => handler(this, result), "ScanCompleted");
    }

    private void ResetAll()
    {
        _sessions.Clear();
        _generation++;
        _notifications?.Clear();
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
    }

    /// <summary>Clears scanner buffers and prevents further processing.</summary>
    public void Dispose()
    {
        lock (_stateLock)
        {
            if (_isDisposed)
                return;

            ResetAll();
            _isDisposed = true;
        }
        GC.SuppressFinalize(this);
    }
}
