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

    internal Action? OnReset { get; set; }

    void IContextualResettableKeyHandler.ResetInput(KeyboardInputContext context)
    {
        InterruptMatching(context.Matches);
        if (context.Reason != InputResetReason.RouteChanged) OnReset?.Invoke();
    }

    private void InterruptMatching(Func<KeyEventArgs, bool> matches)
    {
        lock (_stateLock) _sessions.RemoveMatching(matches);
    }

    internal void Interrupt(KeyEventArgs key)
    {
        lock (_stateLock)
            _sessions.Remove(key);
    }

    private readonly ProfileSnapshot[] _profiles;
    private readonly object _stateLock = new();
    private readonly BarcodeSessionRegistry _sessions;
    private readonly BarcodeRecognizer _recognizer;
    private bool _isDisposed;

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

    internal BarcodeHandler(ProfileSnapshot[] profiles, TimeProvider? timeProvider, bool singleOutcome = false)
    {
        _profiles = profiles;
        var clock = timeProvider ?? TimeProvider.System;
        _sessions = new BarcodeSessionRegistry(profiles, clock);
        _recognizer = new BarcodeRecognizer(profiles, clock, _sessions, singleOutcome);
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
            batch = _recognizer.Process(key, ScanRejected is not null);
        }

        if (batch.Accepted) key.Handled = true;
        for (var i = 0; i < batch.Count; i++)
        {
            if (batch[i].Scan is { } scan)
                OnScanCompleted(scan);
            else if (batch[i].Rejection is { } rejection && ScanRejected is { } observers)
                foreach (EventHandler<ScanRejection> observer in observers.GetInvocationList())
                    Execution.Invoke(() => observer(this, rejection), "ScanRejected");
        }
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
