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
        var frame = sessions.GetOrCreate(key, timestamp, observeRejections, ref batch, ref rejected);
        batch.AddRejections(rejected);
        rejected?.Clear();
        if (frame is null) return batch;

        var fallback = KeyboardTextResolver.Fallback(key);
        var count = key.Text?.Length ?? (fallback.HasValue ? 1 : 0);
        for (var index = 0; index < Math.Max(1, count); index++)
        {
            char? character = count == 0 ? null : key.Text is null ? fallback : key.Text[index];
            Feed(frame, key, character, timestamp, index == 0, observeRejections, ref rejected, ref batch);
        }
        if (observeProgress) batch.Progress = frame.Progress();
        return batch;
    }

    internal void Expire(PendingBoundary pending, bool observeRejections, ref ScanBatch batch)
    {
        ScannerProfileArbitrator.Flush(pending.Frame, ref batch);
        if (pending.Lookahead is not { Count: > 0 } replay) return;
        var origin = pending.Frame.Origin;
        var key = new KeyEventArgs { Device = pending.Frame.States[0].OriginDevice, Platform = origin.Platform, WindowId = origin.Window };
        List<ScanRejection>? rejected = null;
        foreach (var (value, time) in replay)
            Feed(pending.Frame, key, value, time, false, observeRejections, ref rejected, ref batch);
    }

    private void Feed(ScannerFrame frame, KeyEventArgs key, char? input, long time, bool allowLogical,
        bool observeRejections, ref List<ScanRejection>? rejected, ref ScanBatch batch)
    {
        // Only mismatches allocate a stack. Each fallback commits a boundary before replaying its suffix.
        Stack<(char? Value, long Time, bool Logical, bool Replay)>? stack = null;
        var step = (Value: input, Time: time, Logical: allowLogical, Replay: false);
        do
        {
            var character = step.Value;
            var timestamp = step.Time;
            var consumed = batch.Accepted;
            if (arbitration.BeforeInput(frame, character, timestamp, ref batch)?.Lookahead is { Count: > 0 } replay)
            {
                stack ??= new();
                stack.Push(step);
                for (var i = replay.Count - 1; i >= 0; i--)
                    stack.Push((replay[i].Value, replay[i].Time, false, true));
                continue;
            }
            frame.ExpireCandidates(clock, timestamp, observeRejections, ref batch);
            BarcodeScanResult? completed = null;
            var length = -1;
            var fixedFrame = false;
            foreach (var state in frame.States)
            {
                var profile = state.Profile;
                if (frame.Pending is not null && !state.Extending) continue;
                var logical = !step.Replay && profile.EndDelimiter is null && profile.TerminatorKeys.Contains(key.Key);
                if (logical && !step.Logical) continue;
                if (!logical && !state.Feed(character, key.Device, timestamp)) continue;
                if ((completed is null || arbitration.Independent) && (state.Buffer.Length > 0 || state.IsOverflowed))
                {
                    length = state.Buffer.Length;
                    fixedFrame = state.FixedCompletion;
                    var scan = BarcodeValidator.TryCompleteScan(clock, observeRejections, state, key, logical, character, ref rejected);
                    if (scan is not null)
                    {
                        completed = scan;
                        if (arbitration.Independent) frame.Emit(scan, timestamp, ref batch);
                    }
                }
                state.Reset();
            }
            // A complete but invalid extension can fall back to a shorter result.
            // Only replay when no still longer candidate owns this boundary.
            var boundary = frame.Pending;
            bool retry = length >= 0 && completed is null && character.HasValue &&
                boundary?.Outcome?.Scan is not null &&
                frame.States[0].Profile.InvalidExtension == Configuration.InvalidExtensionPolicy.Replay;
            arbitration.Decide(frame, completed, rejected, length, fixedFrame, timestamp, singleOutcome, ref batch);
            if (retry && frame.Pending is { } further)
                further.InheritSuffix(boundary!, character!.Value, timestamp);
            else if (retry)
            {
                stack ??= new();
                stack.Push((character, timestamp, false, step.Replay));
                if (boundary!.Lookahead is { } suffix)
                    for (int i = suffix.Count - 1; i >= 0; i--)
                        stack.Push((suffix[i].Value, suffix[i].Time, false, true));
            }
            rejected?.Clear();
            if (step.Replay) batch.RestoreConsumption(consumed);
        }
        while (stack is not null && stack.TryPop(out step));
    }
}
