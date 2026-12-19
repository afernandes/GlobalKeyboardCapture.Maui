namespace GlobalKeyboardCapture.Maui.Handlers;

// Speculation is bounded by the configured delimiter. Retain native timestamps for replay.
internal sealed class PendingBoundary(ScannerFrame frame, ScanOutcome? outcome, long timestamp, TimeProvider clock)
{
    internal ScannerFrame Frame { get; } = frame;
    internal ScanOutcome? Outcome { get; } = outcome;
    internal long BoundaryTimestamp { get; } = timestamp;
    internal long Timestamp { get; private set; } = timestamp;
    internal ITimer? Timer { get; private set; }
    internal List<(char Value, long Time)>? Lookahead { get; private set; }
    private long _armed;
    private TimeSpan _delay;

    internal void Arm(TimeSpan delay, Action<PendingBoundary> expire)
    {
        if (!Outcome.HasValue) return;
        _armed = clock.GetTimestamp();
        _delay = delay;
        var due = Clamp(delay);
        if (Timer is null)
            Timer = clock.CreateTimer(_ => expire(this), null, due, Timeout.InfiniteTimeSpan);
        else Timer.Change(due, Timeout.InfiniteTimeSpan);
    }

    private static TimeSpan Clamp(TimeSpan value) =>
        TimeSpan.FromMilliseconds(Math.Clamp(Math.Ceiling(value.TotalMilliseconds), 1, int.MaxValue));

    internal void Extend(char value, long time, TimeSpan delay, Action<PendingBoundary> expire)
    {
        (Lookahead ??= []).Add((value, time));
        Timestamp = time;
        Arm(delay, expire);
    }

    internal void UpdateLastInput(long timestamp) => Timestamp = timestamp;

    // A longer delimiter failed validation, but another candidate can still extend it.
    internal void InheritSuffix(PendingBoundary previous, char value, long time)
    {
        Lookahead = previous.Lookahead ?? [];
        Lookahead.Add((value, time));
        Timestamp = time;
    }

    internal bool Due()
    {
        var remaining = _delay - clock.GetElapsedTime(_armed);
        if (remaining <= TimeSpan.Zero) return true;
        Timer?.Change(Clamp(remaining), Timeout.InfiniteTimeSpan);
        return false;
    }
}
