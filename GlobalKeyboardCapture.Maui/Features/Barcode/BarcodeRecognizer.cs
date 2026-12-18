using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class BarcodeRecognizer(TimeProvider clock, BarcodeSessionRegistry sessions,
    ScannerProfileArbitrator arbitration, bool singleOutcome)
{
    internal ScanBatch Process(KeyEventArgs key, bool observeRejections, bool observeProgress)
    {
        if (key.EventType != KeyboardEventType.KeyDown || key.ControlKey || key.AltKey || key.WindowsKey)
            return default;

        var timestamp = ReferenceEquals(clock, TimeProvider.System) && key.InputTimestamp is long captured
            ? captured : clock.GetTimestamp();
        var batch = new ScanBatch();
        List<ScanRejection>? rejected = null;
        var frame = sessions.GetOrCreate(key, timestamp, observeRejections, ref rejected);
        batch.AddRejections(rejected);
        rejected?.Clear();
        if (frame is null) return batch;

        var fallback = KeyboardTextResolver.Fallback(key);
        var count = key.Text?.Length ?? (fallback.HasValue ? 1 : 0);
        for (var index = 0; index < Math.Max(1, count); index++)
        {
            char? character = count == 0 ? null : key.Text is null ? fallback : key.Text[index];
            arbitration.BeforeInput(frame, character, timestamp, ref batch);
            BarcodeScanResult? completed = null;
            var length = -1;
            var fixedFrame = false;
            foreach (var state in frame.States)
            {
                var profile = state.Profile;
                if (frame.Pending is not null && !state.Extending) continue;
                if (state.ResetIfExpired(clock, timestamp) && observeRejections)
                    batch.Add(new ScanRejection(profile.Name, ScanRejectionReason.Timeout, key.WindowId));
                var logical = profile.EndDelimiter is null && profile.TerminatorKeys.Contains(key.Key);
                if (logical && index > 0) continue;
                if (!logical && !state.Feed(character, key.Device, timestamp)) continue;
                if ((completed is null || arbitration.Independent) && (state.Buffer.Length > 0 || state.IsOverflowed))
                {
                    length = state.Buffer.Length;
                    fixedFrame = state.FixedCompletion;
                    var scan = BarcodeValidator.TryCompleteScan(clock, observeRejections, state, key, logical, character, ref rejected);
                    if (scan is not null)
                    {
                        completed = scan;
                        if (arbitration.Independent) batch.Add(scan);
                    }
                }
                state.Reset();
            }
            arbitration.Decide(frame, completed, rejected, length, fixedFrame, timestamp, singleOutcome, ref batch);
            rejected?.Clear();
        }
        if (observeProgress) batch.Progress = frame.Progress();
        return batch;
    }
}
