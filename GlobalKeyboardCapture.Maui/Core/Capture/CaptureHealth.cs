using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class CaptureHealth
{
    private readonly Dictionary<BarcodeHandler, int> _subscriptions = [];
    private readonly Dictionary<KeySequenceHandler, int> _sequences = [];
    private long _sequenceRefusals;
    private void SequenceRefused() => Interlocked.Increment(ref _sequenceRefusals);
    private readonly long[] _rejections = new long[Enum.GetValues<ScanRejectionReason>().Length];
    private readonly long[] _interruptions = new long[Enum.GetValues<InputResetReason>().Length];

    internal void Interrupted(InputResetReason reason) => Interlocked.Increment(ref _interruptions[(int)reason]);

    internal KeyboardHealthDetails Details(KeyboardHealthSnapshot summary, int capacity) => new(summary,
        Enum.GetValues<ScanRejectionReason>().ToDictionary(reason => reason, reason => Interlocked.Read(ref _rejections[(int)reason])),
        Enum.GetValues<InputResetReason>().ToDictionary(reason => reason, reason => Interlocked.Read(ref _interruptions[(int)reason])), capacity)
    { RejectedSequenceSessions = Interlocked.Read(ref _sequenceRefusals) };

    private long _dropped;
    private long _rejected;
    private long _completed;
    private long _lastScan;
    private long _lastInput;

    internal void Input() => Interlocked.Exchange(ref _lastInput, DateTimeOffset.UtcNow.Ticks);
    internal void Dropped() => Interlocked.Increment(ref _dropped);

    internal void Track(HandlerRegistration entry, int delta)
    {
        if (entry.Handler is KeySequenceHandler sequences)
        {
            var count = _sequences.GetValueOrDefault(sequences);
            if (count == 0 && delta > 0) sequences.SessionRefused += SequenceRefused;
            if (count + delta == 0)
            {
                _sequences.Remove(sequences);
                sequences.SessionRefused -= SequenceRefused;
            }
            else _sequences[sequences] = count + delta;
            return;
        }
        if (entry.Handler is not BarcodeHandler scanner) return;
        var previous = _subscriptions.GetValueOrDefault(scanner);
        if (previous == 0 && delta > 0) scanner.FrameObserved += Observe;
        if (previous + delta == 0)
        {
            _subscriptions.Remove(scanner);
            scanner.FrameObserved -= Observe;
        }
        else _subscriptions[scanner] = previous + delta;
    }

    private void Observe(ScanRejectionReason? rejection)
    {
        if (rejection is { } reason)
        {
            Interlocked.Increment(ref _rejections[(int)reason]);
            Interlocked.Increment(ref _rejected);
            return;
        }
        Interlocked.Exchange(ref _lastScan, DateTimeOffset.UtcNow.Ticks);
        Interlocked.Increment(ref _completed);
    }

    private static DateTimeOffset? ReadTime(ref long ticks) =>
        Interlocked.Read(ref ticks) is > 0 and var value ? new DateTimeOffset(value, TimeSpan.Zero) : null;

    internal KeyboardHealthSnapshot Snapshot(HandlerRegistration[] entries, bool disposed, bool suspended,
        int windows, int temporary)
    {
        var scopes = new HashSet<CaptureScope>();
        var handlers = 0;
        long pending = 0;
        foreach (var entry in entries)
        {
            if (!entry.Active || entry.Scope is { IsEnabled: false }) continue;
            handlers++;
            if (entry.Scope is not null) scopes.Add(entry.Scope);
            pending += entry.Queue?.Count ?? 0;
        }
        return new(!disposed && !suspended && windows > 0, suspended, disposed, windows,
            scopes.Count, handlers, pending, Interlocked.Read(ref _dropped), Interlocked.Read(ref _rejected),
            Interlocked.Read(ref _completed), ReadTime(ref _lastInput), ReadTime(ref _lastScan), temporary);
    }
}
