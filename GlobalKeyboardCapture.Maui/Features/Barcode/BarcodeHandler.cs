using System.Runtime.CompilerServices;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>Decodes framed keyboard-wedge input using configured scanner profiles.</summary>
public sealed class BarcodeHandler : IKeyHandler, IDisposable, IResettableKeyHandler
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

    internal void Interrupt(KeyEventArgs key)
    {
        lock (_stateLock)
            _sessions.Remove(key);
    }

    private readonly ProfileSnapshot[] _profiles;
    private readonly object _stateLock = new();
    private readonly BarcodeSessionRegistry _sessions;
    private readonly TimeProvider _timeProvider;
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

    internal BarcodeHandler(ProfileSnapshot[] profiles, TimeProvider? timeProvider)
    {
        _profiles = profiles;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _sessions = new BarcodeSessionRegistry(profiles, _timeProvider);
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

    internal Action<BarcodeReadResult>? ReadOutcome { get; init; }

    /// <inheritdoc/>
    public void HandleKey(KeyEventArgs key)
    {
        ArgumentNullException.ThrowIfNull(key);
        BarcodeScanResult? first = null;
        List<BarcodeScanResult>? remaining = null;
        List<ScanRejection>? rejected = null;
        List<BarcodeReadResult>? outcomes = null;
        lock (_stateLock)
            ProcessKey(key, ref first, ref remaining, ref rejected, ref outcomes);

        if (outcomes is not null)
        {
            foreach (var outcome in outcomes)
                ReadOutcome!(outcome);
        }

        if (first is not null)
        {
            key.Handled = true;
            OnScanCompleted(first);
            if (remaining is not null)
                foreach (var scan in remaining) OnScanCompleted(scan);
        }
        if (rejected is not null && ScanRejected is { } observers)
            foreach (var rejection in rejected)
                foreach (EventHandler<ScanRejection> observer in observers.GetInvocationList())
                    Execution.Invoke(() => observer(this, rejection), "ScanRejected");
    }

    private void ProcessKey(KeyEventArgs key, ref BarcodeScanResult? first,
        ref List<BarcodeScanResult>? remaining, ref List<ScanRejection>? rejected, ref List<BarcodeReadResult>? outcomes)
    {
        ThrowIfDisposed();
        if (key.EventType != KeyboardEventType.KeyDown || key.ControlKey || key.AltKey || key.WindowsKey)
            return;

        var timestamp = ReferenceEquals(_timeProvider, TimeProvider.System) && key.InputTimestamp is long captured
            ? captured : _timeProvider.GetTimestamp();
        var collectRejections = ReadOutcome is not null || ScanRejected is not null;
        var states = _sessions.GetOrCreate(key, timestamp, collectRejections, ref rejected);
        if (states is null)
        {
            if (ReadOutcome is not null && rejected is { Count: > 0 })
                outcomes = [new(BarcodeReadStatus.Rejected, rejection: rejected[0])];
            return;
        }

        var fallback = key.Key == KeyboardKey.Space ? ' ' : key.Character;
        int length = key.Text?.Length ?? (fallback.HasValue ? 1 : 0);
        for (var index = 0; index < Math.Max(1, length); index++)
        {
            char? character = length == 0 ? null : key.Text is null ? fallback : key.Text[index];
            var accepted = false;
            BarcodeScanResult? completed = null;
            foreach (var state in states)
            {
                var profile = state.Profile;
                if (!IsApplicable(profile, key)) continue;
                if (state.ResetIfExpired(_timeProvider, timestamp))
                    BarcodeValidator.Reject(collectRejections, ref rejected, profile.Name, ScanRejectionReason.Timeout, key.WindowId);

                var logical = profile.EndDelimiter is null && profile.TerminatorKeys.Contains(key.Key);
                if (logical && index > 0) continue;
                if (!logical && !state.Feed(character, key.Device, timestamp)) continue;
                if (!accepted && (state.Buffer.Length > 0 || state.IsOverflowed))
                {
                    var scan = BarcodeValidator.TryCompleteScan(_timeProvider, collectRejections, state, key, logical, character, ref rejected);
                    if (scan is not null)
                    {
                        completed = scan;
                        if (first is null) first = scan;
                        else if (ReadOutcome is null) (remaining ??= []).Add(scan);
                        accepted = true;
                    }
                }
                state.Reset();
            }

            if (ReadOutcome is null) continue;
            // A frame can fail one profile and match another at the same delimiter.
            if (completed is not null)
                (outcomes ??= []).Add(new(BarcodeReadStatus.Success, completed));
            else if (rejected is { Count: > 0 })
                (outcomes ??= []).Add(new(BarcodeReadStatus.Rejected, rejection: rejected[0]));
            rejected?.Clear();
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

    private static bool IsApplicable(ProfileSnapshot profile, KeyEventArgs key) =>
        (!profile.DeviceId.HasValue || key.Device?.Id == profile.DeviceId.Value)
        && (profile.DeviceDescriptor is null
            || string.Equals(profile.DeviceDescriptor, key.Device?.Descriptor, StringComparison.OrdinalIgnoreCase));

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
