using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class BarcodeRecognizer(ProfileSnapshot[] profiles, TimeProvider clock, BarcodeSessionRegistry sessions, bool singleOutcome)
{
    internal ScanBatch Process(KeyEventArgs key, bool observeRejections)
    {
        if (key.EventType != KeyboardEventType.KeyDown || key.ControlKey || key.AltKey || key.WindowsKey)
            return default;

        var timestamp = ReferenceEquals(clock, TimeProvider.System) && key.InputTimestamp is long captured
            ? captured : clock.GetTimestamp();
        var batch = new ScanBatch();
        List<ScanRejection>? rejected = null;
        if (!HasProfile(key)) return batch;
        var states = sessions.GetOrCreate(key, timestamp, observeRejections, ref rejected);
        batch.AddRejections(rejected);
        rejected?.Clear();
        if (states is null) return batch;

        var fallback = key.Key == KeyboardKey.Space ? ' ' : key.Character;
        int length = key.Text?.Length ?? (fallback.HasValue ? 1 : 0);
        for (var index = 0; index < Math.Max(1, length); index++)
        {
            char? character = length == 0 ? null : key.Text is null ? fallback : key.Text[index];

            BarcodeScanResult? completed = null;
            foreach (var state in states)
            {
                var profile = state.Profile;
                if (!IsApplicable(profile, key)) continue;
                if (state.ResetIfExpired(clock, timestamp) && observeRejections)
                    batch.Add(new ScanRejection(profile.Name, ScanRejectionReason.Timeout, key.WindowId));

                var logical = profile.EndDelimiter is null && profile.TerminatorKeys.Contains(key.Key);
                if (logical && index > 0) continue;
                if (!logical && !state.Feed(character, key.Device, timestamp)) continue;
                if (completed is null && (state.Buffer.Length > 0 || state.IsOverflowed))
                {
                    var scan = BarcodeValidator.TryCompleteScan(clock, observeRejections, state, key, logical, character, ref rejected);
                    if (scan is not null)
                    {
                        completed = scan;
                    }
                }
                state.Reset();
            }

            if (completed is not null)
                batch.Add(completed);
            if (!singleOutcome)
                batch.AddRejections(rejected);
            else if (completed is null && rejected is { Count: > 0 })
                batch.Add(rejected[0]);
            rejected?.Clear();
        }
        return batch;
    }

    private bool HasProfile(KeyEventArgs key)
    {
        foreach (var profile in profiles)
            if (IsApplicable(profile, key)) return true;
        return false;
    }

    private static bool IsApplicable(ProfileSnapshot profile, KeyEventArgs key) =>
        (!profile.DeviceId.HasValue || key.Device?.Id == profile.DeviceId.Value)
        && (profile.DeviceDescriptor is null
            || string.Equals(profile.DeviceDescriptor, key.Device?.Descriptor, StringComparison.OrdinalIgnoreCase));
}
