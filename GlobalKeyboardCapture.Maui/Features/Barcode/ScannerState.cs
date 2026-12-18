using System.Text;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class ScannerState(ProfileSnapshot profile, CancellationToken lifetime)
{
    internal CancellationToken Lifetime { get; } = lifetime;
    internal KeyboardDeviceInfo? OriginDevice { get; init; }
    public ProfileSnapshot Profile { get; } = profile;
    public StringBuilder Buffer { get; } = new(50);
    public KeyboardDeviceInfo? Device { get; private set; }
    public long FirstTimestamp { get; private set; }
    public long LastTimestamp { get; private set; }
    public bool IsOverflowed { get; private set; }

    private long _lastPayloadTimestamp;
    // Ring of timestamps for the uncommitted delimiter prefix, in receive order.
    private readonly long[] _timestamps = new long[profile.EndDelimiter?.Length ?? 0];
    private int _start;
    private int _matched;
    internal int Matched => _matched;
    internal bool Extending { get; set; }
    private bool _started;
    internal ScannerPhase Phase => IsOverflowed ? ScannerPhase.Overflow :
        FixedCompletion || (_matched > 0 && _matched == _timestamps.Length) ? ScannerPhase.Resolving :
        _matched > 0 ? ScannerPhase.MatchingDelimiter :
        _started || Buffer.Length > 0 ? ScannerPhase.Receiving : ScannerPhase.Idle;
    public bool Active => Phase != ScannerPhase.Idle;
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
                for (var i = 0; i < _matched - retained; i++)
                {
                    Append(delimiter[i], device, _timestamps[_start]);
                    _start = (_start + 1) % delimiter.Length;
                }
                _matched = retained;
            }
            if (character == delimiter[_matched])
            {
                _timestamps[(_start + _matched) % delimiter.Length] = timestamp;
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
        if (!Active || !ScannerTimingPolicy.Expired(timeProvider.GetElapsedTime(LastTimestamp, timestamp), Profile.InterCharacterTimeout))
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
        Extending = false;
        Buffer.Clear();
        Device = null;
        FirstTimestamp = 0;
        LastTimestamp = 0;
        _started = false;
        _start = 0;
        _matched = 0;
        FixedCompletion = false;
        IsOverflowed = false;
    }
}
