using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Bounded, in-memory diagnostics. Content is omitted unless explicitly enabled.</summary>
public sealed class KeyboardRecorder : IKeyHandler
{
    private readonly object _gate = new();
    private readonly Queue<KeyboardRecordingEntry> _entries = [];
    private readonly TimeProvider _time;
    private readonly long _start;
    private readonly int _capacity;
    private readonly bool _includeContent;

    /// <summary>Creates a bounded recorder. Enable content only with user consent, never for password entry.</summary>
    public KeyboardRecorder(int capacity = 256, bool includeContent = false, TimeProvider? timeProvider = null)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        _capacity = capacity;
        _includeContent = includeContent;
        _time = timeProvider ?? TimeProvider.System;
        _start = _time.GetTimestamp();
    }
    /// <inheritdoc/>
    public bool ShouldHandle(KeyEventArgs key) => true;
    /// <inheritdoc/>
    public void HandleKey(KeyEventArgs key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var snapshot = _includeContent ? key.CreateSnapshot() : new KeyEventArgs
        {
            Platform = key.Platform,
            EventType = key.EventType,
            RepeatCount = key.RepeatCount
        };
        snapshot.Handled = false;
        lock (_gate)
        {
            if (_entries.Count == _capacity) _entries.Dequeue();
            _entries.Enqueue(new KeyboardRecordingEntry(_time.GetElapsedTime(_start), snapshot, _includeContent));
        }
    }
    /// <summary>Gets detached immutable entries in input order.</summary>
    public IReadOnlyList<KeyboardRecordingEntry> GetSnapshot()
    {
        lock (_gate) return _entries.ToArray();
    }
    /// <summary>Removes all recorded content.</summary>
    public void Clear() { lock (_gate) _entries.Clear(); }

    /// <summary>Replays content-enabled events into a handler, never into the operating system.</summary>
    public static async Task ReplayAsync(IReadOnlyList<KeyboardRecordingEntry> entries, IKeyHandler target,
        bool preserveTiming = false, TimeProvider? timeProvider = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(target);
        foreach (var entry in entries)
            if (!entry.ContainsContent) throw new InvalidOperationException("Redacted recordings cannot replay key content.");
        var previous = TimeSpan.Zero;
        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var delay = entry.Elapsed - previous;
            if (preserveTiming && delay > TimeSpan.Zero)
                await Task.Delay(delay, timeProvider ?? TimeProvider.System, cancellationToken).ConfigureAwait(false);
            previous = entry.Elapsed;
            var key = entry.GetEvent();
            if (!target.ShouldHandle(key)) continue;
            if (target is IAsyncKeyHandler asyncTarget)
                await asyncTarget.HandleKeyAsync(key, cancellationToken).ConfigureAwait(false);
            else target.HandleKey(key);
        }
    }
}
