using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

// Access is serialized by the owning handler's state lock.
internal sealed class BarcodeSessionRegistry(ProfileSnapshot[] profiles, TimeProvider clock)
{
    private const int SessionLimit = 64;
    private readonly Dictionary<KeyboardSourceId, ScannerFrame> _deviceStates = [];

    internal void RemoveMatching(Func<KeyEventArgs, bool> matches, List<ScannerProgress>? interrupted)
    {
        foreach (var entry in _deviceStates)
        {
            var source = new KeyEventArgs
            {
                WindowId = entry.Key.Window,
                Platform = entry.Key.Platform,
                Device = entry.Value.States[0].OriginDevice
            };
            if (matches(source))
            {
                if (interrupted is not null && entry.Value.Progress() is { } item)
                    interrupted.Add(item with { Stage = ScannerStage.Interrupted });
                entry.Value.Reset();
                _deviceStates.Remove(entry.Key);
            }
        }
    }

    internal void Clear()
    {
        foreach (var frame in _deviceStates.Values) frame.Reset();
        _deviceStates.Clear();
    }

    internal ScannerFrame? GetOrCreate(
        KeyEventArgs key,
        long timestamp,
        bool observed,
        ref List<ScanRejection>? rejected)
    {
        var identity = KeyboardSourceId.From(key);
        if (_deviceStates.TryGetValue(identity, out var states) && (states.States[0].Lifetime.IsCancellationRequested || states.States[0].OriginDevice != key.Device))
        {
            states.Reset();
            _deviceStates.Remove(identity);
            states = null;
        }
        if (states is null)
        {
            var matches = 0;
            foreach (var profile in profiles) if (Applies(profile, key.Device)) matches++;
            if (matches == 0) return null;
            // Expire inactive sessions before accepting a new device; never evict an active scan.
            foreach (var entry in _deviceStates)
            {
                if (entry.Value.States[0].Lifetime.IsCancellationRequested)
                {
                    entry.Value.Reset();
                    _deviceStates.Remove(entry.Key);
                    continue;
                }
                if (entry.Value.Pending?.Outcome.HasValue == true) continue;
                foreach (var state in entry.Value.States)
                    if (state.ResetIfExpired(clock, timestamp))
                        BarcodeValidator.Reject(observed, ref rejected, state.Profile.Name, ScanRejectionReason.Timeout, entry.Key.Window);
                if (Array.TrueForAll(entry.Value.States, state => !state.Active))
                    _deviceStates.Remove(entry.Key);
            }
            if (_deviceStates.Count >= SessionLimit)
            {
                BarcodeValidator.Reject(observed, ref rejected, null, ScanRejectionReason.SessionLimitReached, key.WindowId);
                return null;
            }
            var selected = new ScannerState[matches];
            var index = 0;
            foreach (var profile in profiles)
                if (Applies(profile, key.Device))
                    selected[index++] = new ScannerState(profile, key.InputLifetime) { OriginDevice = key.Device };
            states = new ScannerFrame(selected, identity);
            _deviceStates.Add(identity, states);
        }
        return states;
    }

    private static bool Applies(ProfileSnapshot profile, KeyboardDeviceInfo? device) =>
        (!profile.DeviceId.HasValue || profile.DeviceId == device?.Id) &&
        (profile.DeviceDescriptor is null || StringComparer.OrdinalIgnoreCase.Equals(profile.DeviceDescriptor, device?.Descriptor));
}
