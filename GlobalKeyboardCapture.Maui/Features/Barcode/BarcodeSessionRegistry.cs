using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

// Access is serialized by the owning handler's state lock.
internal sealed class BarcodeSessionRegistry(ProfileSnapshot[] profiles, TimeProvider clock, ReaderScanHistory? history = null)
{
    private readonly InputSessionRegistry<ScannerFrame> _deviceStates = new(frame => frame.Reset());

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
                _deviceStates.Remove(entry.Key);
            }
        }
    }

    internal void Clear()
    {
        _deviceStates.Clear();
    }

    internal ScannerFrame? GetOrCreate(
        KeyEventArgs key,
        long timestamp,
        bool observed,
        ref ScanBatch batch,
        ref List<ScanRejection>? rejected)
    {
        var identity = KeyboardSourceId.From(key);
        if (_deviceStates.TryGetValue(identity, out var states) && (states.States[0].Lifetime.IsCancellationRequested || !Compatible(states.States[0].OriginDevice, key.Device)))
        {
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
                    _deviceStates.Remove(entry.Key);
                    continue;
                }
                if (entry.Value.Pending?.Outcome.HasValue == true) continue;
                entry.Value.ExpireCandidates(clock, timestamp, observed, ref batch);
                if (entry.Value.History?.Recent(timestamp) != true && Array.TrueForAll(entry.Value.States, state => !state.Active))
                    _deviceStates.Remove(entry.Key);
            }
            if (_deviceStates.Full)
            {
                BarcodeValidator.Reject(observed, ref rejected, null, ScanRejectionReason.SessionLimitReached, key.WindowId);
                return null;
            }
            var selected = new ScannerState[matches];
            var index = 0;
            foreach (var profile in profiles)
                if (Applies(profile, key.Device))
                    selected[index++] = new ScannerState(profile, key.InputLifetime) { OriginDevice = key.Device };
            DuplicateScanHistory? duplicates = null;
            if (profiles[0].Duplicates != Configuration.DuplicateScanPolicy.Allow)
            {
                duplicates = history is null ? new(clock, profiles[0].Duplicates, profiles[0].RepeatWindow) :
                    history.Get(identity, profiles[0], clock);
                if (duplicates is null)
                {
                    BarcodeValidator.Reject(observed, ref rejected, null, ScanRejectionReason.SessionLimitReached, key.WindowId);
                    return null;
                }
            }
            states = new ScannerFrame(selected, identity) { History = duplicates };
            _deviceStates.Add(identity, states);
        }
        return states;
    }

    private static bool Compatible(KeyboardDeviceInfo? a, KeyboardDeviceInfo? b) =>
        ReferenceEquals(a, b) || (a?.IsVirtual == b?.IsVirtual && a?.IsExternal == b?.IsExternal &&
            StringComparer.OrdinalIgnoreCase.Equals(a?.Descriptor, b?.Descriptor));

    private static bool Applies(ProfileSnapshot profile, KeyboardDeviceInfo? device) =>
        (!profile.DeviceId.HasValue || profile.DeviceId == device?.Id) &&
        (profile.DeviceDescriptor is null || StringComparer.OrdinalIgnoreCase.Equals(profile.DeviceDescriptor, device?.Descriptor));
}
