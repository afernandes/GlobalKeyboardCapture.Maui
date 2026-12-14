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
    }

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

    /// <inheritdoc/>
    public void HandleKey(KeyEventArgs key)
    {
        ArgumentNullException.ThrowIfNull(key);
        BarcodeScanResult? first = null;
        List<BarcodeScanResult>? remaining = null;
        List<ScanRejection>? rejected = null;
        lock (_stateLock)
            ProcessKey(key, ref first, ref remaining, ref rejected);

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
        ref List<BarcodeScanResult>? remaining, ref List<ScanRejection>? rejected)
    {
        ThrowIfDisposed();
        if (key.EventType != KeyboardEventType.KeyDown || key.ControlKey || key.AltKey || key.WindowsKey)
            return;

        var timestamp = ReferenceEquals(_timeProvider, TimeProvider.System) && key.InputTimestamp is long captured
            ? captured : _timeProvider.GetTimestamp();
        var states = _sessions.GetOrCreate(key, timestamp, ScanRejected is not null, ref rejected);
        if (states is null) return;

        var fallback = key.Key == KeyboardKey.Space ? ' ' : key.Character;
        int length = key.Text?.Length ?? (fallback.HasValue ? 1 : 0);
        for (var index = 0; index < Math.Max(1, length); index++)
        {
            char? character = length == 0 ? null : key.Text is null ? fallback : key.Text[index];
            var accepted = false;
            foreach (var state in states)
            {
                var profile = state.Profile;
                if (!IsApplicable(profile, key)) continue;
                if (state.ResetIfExpired(_timeProvider, timestamp))
                    BarcodeValidator.Reject(ScanRejected is not null, ref rejected, profile.Name, ScanRejectionReason.Timeout, key.WindowId);

                var logical = profile.EndDelimiter is null && profile.TerminatorKeys.Contains(key.Key);
                if (logical && index > 0) continue;
                if (!logical && !state.Feed(character, key.Device, timestamp)) continue;
                if (!accepted && (state.Buffer.Length > 0 || state.IsOverflowed))
                {
                    var scan = BarcodeValidator.TryCompleteScan(_timeProvider, ScanRejected is not null, state, key, logical, character, ref rejected);
                    if (scan is not null)
                    {
                        if (first is null) first = scan;
                        else (remaining ??= []).Add(scan);
                        accepted = true;
                    }
                }
                state.Reset();
            }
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
