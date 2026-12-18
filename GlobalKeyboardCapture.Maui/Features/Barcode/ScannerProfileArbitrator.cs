using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class ScannerProfileArbitrator(ScannerMatchPolicy policy, TimeProvider clock, Action<PendingBoundary> expire)
{
    internal bool Independent => policy == ScannerMatchPolicy.Independent;

    internal void BeforeInput(ScannerFrame frame, char? character, long timestamp, ref ScanBatch batch)
    {
        if (frame.Pending is not { } pending) return;
        var delay = TimeSpan.Zero;
        foreach (var state in frame.States)
        {
            if (!state.Extending) continue;
            if (character is char next && clock.GetElapsedTime(pending.Timestamp, timestamp) < state.Profile.InterCharacterTimeout &&
                (state.Profile.EndDelimiter is { } delimiter ? next == delimiter[state.Matched] :
                    state.Profile.TerminatorCharacters.Contains(next)))
            {
                if (state.Profile.InterCharacterTimeout > delay) delay = state.Profile.InterCharacterTimeout;
            }
            else state.Reset();
        }
        if (delay > TimeSpan.Zero)
        {
            // Each additional delimiter character starts a new inter-character deadline.
            Defer(frame, pending.Outcome, timestamp, delay);
            return;
        }
        Flush(frame, ref batch);
    }

    private void Defer(ScannerFrame frame, ScanOutcome? outcome, long timestamp, TimeSpan delay)
    {
        var next = new PendingBoundary(frame, outcome, timestamp);
        frame.SetPending(next);
        if (outcome.HasValue)
            next.Timer = clock.CreateTimer(_ => expire(next), null,
                TimeSpan.FromMilliseconds(Math.Min(delay.TotalMilliseconds, int.MaxValue)), Timeout.InfiniteTimeSpan);
    }

    internal static void Flush(ScannerFrame frame, ref ScanBatch batch)
    {
        if (frame.Pending?.Outcome is { } outcome)
        {
            if (outcome.Scan is { } scan) batch.Add(scan);
            else if (outcome.Rejection is { } rejection) batch.Add(rejection);
        }
        foreach (var state in frame.States)
            if (state.Extending) state.Reset();
        frame.SetPending(null);
    }

    internal void Decide(ScannerFrame frame, BarcodeScanResult? scan, List<ScanRejection>? rejected,
        int length, bool fixedFrame, long timestamp, bool singleOutcome, ref ScanBatch batch)
    {
        var pending = frame.Pending;
        if (length < 0) return;
        if (pending is not null)
        {
            frame.SetPending(null);
            if (!pending.Outcome.HasValue)
            {
                frame.Reset();
                return;
            }
            if (scan is null && pending.Outcome.Value.Scan is { } shorter) scan = shorter;
        }

        if (!Independent && frame.States.Length > 1)
        {
            var delay = TimeSpan.Zero;
            foreach (var state in frame.States)
            {
                if (!state.Active || state.Buffer.Length != length) continue;
                if (fixedFrame && scan is not null && state.Profile.EndDelimiter is null && state.Profile.TerminatorCharacters.Count == 0)
                {
                    state.Reset();
                    continue;
                }
                if (!fixedFrame && state.Matched == 0) continue;
                if (state.Profile.EndDelimiter is null && state.Profile.TerminatorCharacters.Count == 0) continue;
                state.Extending = true;
                if (state.Profile.InterCharacterTimeout > delay) delay = state.Profile.InterCharacterTimeout;
            }
            if (delay > TimeSpan.Zero)
            {
                var trailing = scan is not null && policy != ScannerMatchPolicy.LongestMatch;
                Defer(frame, trailing ? null : new ScanOutcome(scan, rejected?.FirstOrDefault()), timestamp, delay);
                if (!trailing)
                {
                    if (scan is not null) batch.Reserve();
                    return;
                }
            }
        }
        if (scan is not null && !Independent) batch.Add(scan);
        if (!singleOutcome) batch.AddRejections(rejected);
        else if (scan is null && rejected is { Count: > 0 }) batch.Add(rejected[0]);
    }
}
