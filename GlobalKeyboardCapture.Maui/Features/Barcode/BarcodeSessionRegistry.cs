using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

// Access is serialized by the owning handler's state lock.
internal sealed class BarcodeSessionRegistry(ProfileSnapshot[] profiles, TimeProvider clock)
{
    private const int SessionLimit = 64;
    private readonly Dictionary<(KeyboardPlatform Platform, long Window, int? Id, long Connection), ScannerState[]> _deviceStates = [];

    internal void RemoveMatching(Func<KeyEventArgs, bool> matches)
    {
        foreach (var entry in _deviceStates)
        {
            var source = new KeyEventArgs
            {
                WindowId = entry.Key.Window,
                Platform = entry.Key.Platform,
                Device = entry.Value[0].OriginDevice
            };
            if (matches(source)) _deviceStates.Remove(entry.Key);
        }
    }

    internal void Clear() => _deviceStates.Clear();

    internal void Remove(KeyEventArgs key) => _deviceStates.Remove(Identity(key));

    private static (KeyboardPlatform, long, int?, long) Identity(KeyEventArgs key) =>
        (key.Platform, key.WindowId, key.Device?.Id, key.Device?.ConnectionId ?? 0);

    internal ScannerState[]? GetOrCreate(
        KeyEventArgs key,
        long timestamp,
        bool observed,
        ref List<ScanRejection>? rejected)
    {
        var identity = Identity(key);
        if (_deviceStates.TryGetValue(identity, out var states) && states[0].Lifetime.IsCancellationRequested)
        {
            _deviceStates.Remove(identity);
            states = null;
        }
        if (states is null)
        {
            // Expire inactive sessions before accepting a new device; never evict an active scan.
            foreach (var entry in _deviceStates)
            {
                if (entry.Value[0].Lifetime.IsCancellationRequested)
                {
                    _deviceStates.Remove(entry.Key);
                    continue;
                }
                foreach (var state in entry.Value)
                    if (state.ResetIfExpired(clock, timestamp))
                        BarcodeValidator.Reject(observed, ref rejected, state.Profile.Name, ScanRejectionReason.Timeout, entry.Key.Window);
                if (Array.TrueForAll(entry.Value, state => !state.Active))
                    _deviceStates.Remove(entry.Key);
            }
            if (_deviceStates.Count >= SessionLimit)
            {
                BarcodeValidator.Reject(observed, ref rejected, null, ScanRejectionReason.SessionLimitReached, key.WindowId);
                return null;
            }
            states = new ScannerState[profiles.Length];
            for (var i = 0; i < states.Length; i++)
                states[i] = new ScannerState(profiles[i], key.InputLifetime) { OriginDevice = key.Device };
            _deviceStates.Add(identity, states);
        }
        return states;
    }
}
