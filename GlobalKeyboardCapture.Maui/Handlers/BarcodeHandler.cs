using System.Runtime.CompilerServices;
using System.Text;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Configuration;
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
    private const int DEFAULT_BUFFER_CAPACITY = 50;

    private readonly ScannerState[] _states;
    private readonly object _stateLock = new();
    private readonly Dictionary<(KeyboardPlatform Platform, long Window, int? Id, long Connection), ScannerState[]> _deviceStates = [];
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
    {
        ArgumentNullException.ThrowIfNull(options);
        _timeProvider = timeProvider ?? TimeProvider.System;

        if (options.BarcodeProfiles.Count == 0)
        {
            ValidateLegacyOptions(options);
            _states =
            [
                new ScannerState(new ProfileSnapshot(
                    "Default",
                    TimeSpan.FromMilliseconds(options.BarcodeTimeout),
                    options.MinBarcodeLength,
                    options.MaxBarcodeLength,
                    [KeyboardKey.Enter],
                    [],
                    null,
                    null,
                    false,
                    false,
                    true,
                    true,
                    true,
                    null,
                    null))
            ];
            return;
        }

        _states = new ScannerState[options.BarcodeProfiles.Count];
        for (var i = 0; i < options.BarcodeProfiles.Count; i++)
        {
            var profile = options.BarcodeProfiles[i]
                ?? throw new ArgumentException("Barcode profiles cannot contain null entries.", nameof(options));
            _states[i] = new ScannerState(ProfileSnapshot.Create(profile));
        }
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
        for (var i = 0; i < _states.Length; i++)
        {
            if (_states[i].Profile.TerminatorKeys.Contains(logicalKey))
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

    private void Reject(ref List<ScanRejection>? rejected, string? profile, ScanRejectionReason reason, long window)
    {
        if (ScanRejected is not null)
            (rejected ??= []).Add(new ScanRejection(profile, reason, window));
    }

    private void ProcessKey(KeyEventArgs key, ref BarcodeScanResult? first,
        ref List<BarcodeScanResult>? remaining, ref List<ScanRejection>? rejected)
    {
        ThrowIfDisposed();
        if (key.EventType != KeyboardEventType.KeyDown || key.ControlKey || key.AltKey || key.WindowsKey)
            return;

        var timestamp = ReferenceEquals(_timeProvider, TimeProvider.System) && key.InputTimestamp is long captured
            ? captured : _timeProvider.GetTimestamp();
        var identity = (key.Platform, key.WindowId, key.Device?.Id, key.Device?.ConnectionId ?? 0);
        if (!_deviceStates.TryGetValue(identity, out var states))
        {
            // Expire inactive sessions before accepting a new device; never evict an active scan.
            foreach (var entry in _deviceStates.ToArray())
            {
                foreach (var state in entry.Value)
                    if (state.ResetIfExpired(_timeProvider, timestamp))
                        Reject(ref rejected, state.Profile.Name, ScanRejectionReason.Timeout, entry.Key.Window);
                if (Array.TrueForAll(entry.Value, state => !state.Active))
                    _deviceStates.Remove(entry.Key);
            }
            if (_deviceStates.Count >= 64)
            {
                Reject(ref rejected, null, ScanRejectionReason.SessionLimitReached, key.WindowId);
                return;
            }
            states = new ScannerState[_states.Length];
            for (var i = 0; i < states.Length; i++)
                states[i] = new ScannerState(_states[i].Profile);
            _deviceStates.Add(identity, states);
        }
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
                    Reject(ref rejected, profile.Name, ScanRejectionReason.Timeout, key.WindowId);

                var logical = profile.EndDelimiter is null && profile.TerminatorKeys.Contains(key.Key);
                if (logical && index > 0) continue;
                if (!logical && !state.Feed(character, key.Device, timestamp)) continue;
                if (!accepted && (state.Buffer.Length > 0 || state.IsOverflowed))
                {
                    var scan = TryCompleteScan(state, key, logical, character, ref rejected);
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

    private BarcodeScanResult? TryCompleteScan(ScannerState state, KeyEventArgs terminator,
        bool logical, char? character, ref List<ScanRejection>? rejected)
    {
        if (state.IsOverflowed)
        {
            Reject(ref rejected, state.Profile.Name, ScanRejectionReason.TooLong, terminator.WindowId);
            return null;
        }

        var profile = state.Profile;
        var rawValue = state.Buffer.ToString();
        var value = profile.TrimWhitespace ? rawValue.Trim() : rawValue;

        var hasPrefix = profile.Prefix is not null
            && value.StartsWith(profile.Prefix, StringComparison.Ordinal);
        if (profile.RequirePrefix && !hasPrefix)
        {
            Reject(ref rejected, profile.Name, ScanRejectionReason.MissingPrefix, terminator.WindowId);
            return null;
        }

        var prefixRemoved = hasPrefix && profile.StripPrefix;
        if (prefixRemoved)
            value = value[profile.Prefix!.Length..];

        var hasSuffix = profile.Suffix is not null
            && value.EndsWith(profile.Suffix, StringComparison.Ordinal);
        if (profile.RequireSuffix && !hasSuffix)
        {
            Reject(ref rejected, profile.Name, ScanRejectionReason.MissingSuffix, terminator.WindowId);
            return null;
        }

        var suffixRemoved = hasSuffix && profile.StripSuffix;
        if (suffixRemoved)
            value = value[..^profile.Suffix!.Length];

        if (profile.TrimWhitespace)
            value = value.Trim();

        if (value.Length < profile.MinLength)
        {
            Reject(ref rejected, profile.Name, ScanRejectionReason.TooShort, terminator.WindowId);
            return null;
        }

        var duration = state.GetDuration(_timeProvider);
        if (profile.MaxAverageInterCharacterDelay.HasValue && state.Buffer.Length > 1)
        {
            var averageTicks = duration.Ticks / (state.Buffer.Length - 1);
            if (TimeSpan.FromTicks(averageTicks) > profile.MaxAverageInterCharacterDelay.Value)
            {
                Reject(ref rejected, profile.Name, ScanRejectionReason.TypingTooSlow, terminator.WindowId);
                return null;
            }
        }

        return new BarcodeScanResult
        {
            Value = value,
            RawValue = rawValue,
            ProfileName = profile.Name,
            Duration = duration,
            CharacterCount = state.Buffer.Length,
            Device = state.Device,
            WindowId = terminator.WindowId,
            TerminatorKey = logical ? terminator.Key : KeyboardKey.None,
            TerminatorCharacter = logical || state.FixedCompletion ? null : character,
            PrefixRemoved = prefixRemoved,
            SuffixRemoved = suffixRemoved
        };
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
        _deviceStates.Clear();
    }

    private static bool IsApplicable(ProfileSnapshot profile, KeyEventArgs key) =>
        (!profile.DeviceId.HasValue || key.Device?.Id == profile.DeviceId.Value)
        && (profile.DeviceDescriptor is null
            || string.Equals(profile.DeviceDescriptor, key.Device?.Descriptor, StringComparison.OrdinalIgnoreCase));

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
    }

    private static void ValidateLegacyOptions(KeyHandlerOptions options)
    {
        if (options.BarcodeTimeout <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "Barcode timeout must be greater than zero.");
        if (options.MinBarcodeLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "Minimum barcode length must be greater than zero.");
        if (options.MaxBarcodeLength < options.MinBarcodeLength)
            throw new ArgumentOutOfRangeException(nameof(options), "Maximum barcode length must be greater than or equal to the minimum length.");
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

    private sealed class ScannerState(ProfileSnapshot profile)
    {
        public ProfileSnapshot Profile { get; } = profile;
        public StringBuilder Buffer { get; } = new(DEFAULT_BUFFER_CAPACITY);
        public KeyboardDeviceInfo? Device { get; private set; }
        public long FirstTimestamp { get; private set; }
        public long LastTimestamp { get; private set; }
        public bool IsOverflowed { get; private set; }

        private long _lastPayloadTimestamp;
        private int _matched;
        private bool _started;
        public bool Active => _started || Buffer.Length > 0 || IsOverflowed || _matched > 0;
        public bool FixedCompletion { get; private set; }

        public bool Feed(char? input, KeyboardDeviceInfo? device, long timestamp)
        {
            if (input is not char character) return false;
            if (Profile.StartCharacter.HasValue && !_started)
            {
                if (character == Profile.StartCharacter)
                {
                    _started = true;
                    LastTimestamp = timestamp;
                }
                return false;
            }

            if (Profile.EndDelimiter is { } delimiter)
            {
                // Keep partial delimiters outside the payload and its length limit.
                while (_matched > 0 && character != delimiter[_matched])
                {
                    int retained = Profile.Failure[_matched - 1];
                    for (var i = 0; i < _matched - retained; i++) Append(delimiter[i], device, LastTimestamp);
                    _matched = retained;
                }
                if (character == delimiter[_matched])
                {
                    _matched++;
                    LastTimestamp = timestamp;
                    return _matched == delimiter.Length;
                }
            }
            else if (Profile.TerminatorCharacters.Contains(character)) return true;

            Append(character, device, timestamp);
            FixedCompletion = Buffer.Length == Profile.FixedLength;
            return FixedCompletion;
        }

        private void Append(char character, KeyboardDeviceInfo? device, long timestamp)
        {
            if (IsOverflowed)
            {
                LastTimestamp = timestamp;
                return;
            }

            if (Buffer.Length >= Profile.MaxLength)
            {
                Buffer.Clear();
                IsOverflowed = true;
                LastTimestamp = timestamp;
                return;
            }

            if (Buffer.Length == 0)
            {
                FirstTimestamp = timestamp;
                Device = device;
            }

            Buffer.Append(character);
            _lastPayloadTimestamp = timestamp;
            LastTimestamp = timestamp;
        }

        public bool ResetIfExpired(TimeProvider timeProvider, long timestamp)
        {
            if (!Active || timeProvider.GetElapsedTime(LastTimestamp, timestamp) < Profile.InterCharacterTimeout)
                return false;
            Reset();
            return true;
        }

        public TimeSpan GetDuration(TimeProvider timeProvider) =>
            Buffer.Length > 1
                ? timeProvider.GetElapsedTime(FirstTimestamp, _lastPayloadTimestamp)
                : TimeSpan.Zero;

        public void Reset()
        {
            Buffer.Clear();
            Device = null;
            FirstTimestamp = 0;
            LastTimestamp = 0;
            _started = false;
            _matched = 0;
            FixedCompletion = false;
            IsOverflowed = false;
        }
    }

    private sealed record ProfileSnapshot(
        string Name,
        TimeSpan InterCharacterTimeout,
        int MinLength,
        int MaxLength,
        HashSet<KeyboardKey> TerminatorKeys,
        HashSet<char> TerminatorCharacters,
        string? Prefix,
        string? Suffix,
        bool RequirePrefix,
        bool RequireSuffix,
        bool StripPrefix,
        bool StripSuffix,
        bool TrimWhitespace,
        TimeSpan? MaxAverageInterCharacterDelay,
        int? DeviceId,
        char? StartCharacter = null,
        string? EndDelimiter = null,
        int? FixedLength = null,
        string? DeviceDescriptor = null)
    {
        public int[] Failure { get; } = BuildFailure(EndDelimiter);

        private static int[] BuildFailure(string? delimiter)
        {
            if (delimiter is null) return [];
            var table = new int[delimiter.Length];
            for (int i = 1, matched = 0; i < delimiter.Length; i++)
            {
                while (matched > 0 && delimiter[i] != delimiter[matched]) matched = table[matched - 1];
                if (delimiter[i] == delimiter[matched]) matched++;
                table[i] = matched;
            }
            return table;
        }

        public static ProfileSnapshot Create(BarcodeScannerProfile profile)
        {
            if (profile.InterCharacterTimeout <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(profile));
            if (profile.MinLength <= 0)
                throw new ArgumentOutOfRangeException(nameof(profile));
            if (profile.MaxLength < profile.MinLength)
                throw new ArgumentOutOfRangeException(nameof(profile));
            if (profile.EndDelimiter is { Length: 0 } || profile.FixedLength < profile.MinLength
                || profile.FixedLength > profile.MaxLength || (profile.FixedLength.HasValue && profile.EndDelimiter is not null))
                throw new ArgumentException("Invalid or conflicting frame boundaries.", nameof(profile));
            if (profile.TerminatorKeys.Count == 0 && profile.TerminatorCharacters.Count == 0
                && profile.EndDelimiter is null && profile.FixedLength is null)
                throw new ArgumentException("A barcode scanner profile requires at least one terminator.", nameof(profile));
            if (profile.RequirePrefix && string.IsNullOrEmpty(profile.Prefix))
                throw new ArgumentException("A required barcode prefix cannot be empty.", nameof(profile));
            if (profile.RequireSuffix && string.IsNullOrEmpty(profile.Suffix))
                throw new ArgumentException("A required barcode suffix cannot be empty.", nameof(profile));
            if (profile.MaxAverageInterCharacterDelay <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(profile));

            return new ProfileSnapshot(
                profile.Name,
                profile.InterCharacterTimeout,
                profile.MinLength,
                profile.MaxLength,
                new HashSet<KeyboardKey>(profile.TerminatorKeys),
                new HashSet<char>(profile.TerminatorCharacters),
                profile.Prefix,
                profile.Suffix,
                profile.RequirePrefix,
                profile.RequireSuffix,
                profile.StripPrefix,
                profile.StripSuffix,
                profile.TrimWhitespace,
                profile.MaxAverageInterCharacterDelay,
                profile.DeviceId,
                profile.StartCharacter,
                profile.EndDelimiter,
                profile.FixedLength,
                profile.DeviceDescriptor);
        }
    }
}
