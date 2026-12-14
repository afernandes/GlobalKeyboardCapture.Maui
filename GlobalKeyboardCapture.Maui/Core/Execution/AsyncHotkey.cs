namespace GlobalKeyboardCapture.Maui.Core.Execution;

internal sealed class AsyncHotkey(
    Func<CancellationToken, Task> callback,
    KeyboardConcurrencyPolicy policy,
    int capacity,
    KeyboardActionDispatcher dispatcher)
{
    private readonly object _gate = new();
    private readonly HashSet<CancellationTokenSource> _active = [];
    private readonly Queue<CancellationToken> _pending = new();
    private long _nextTicket;
    private long? _scheduled;

    public void Reset()
    {
        lock (_gate)
        {
            CancelActive();
        }
    }

    private void CancelActive()
    {
        _pending.Clear();
        _scheduled = null;
        foreach (var source in _active) _ = ObserveCancellation(source.CancelAsync());
        _active.Clear();
    }

    private async Task ObserveCancellation(Task cancellation)
    {
        try { await cancellation.ConfigureAwait(false); }
        catch (Exception error) { dispatcher.Report("HotkeyCancellation", error); }
    }

    public void Invoke(CancellationToken lifetime)
    {
        CancellationTokenSource source;
        lock (_gate)
        {
            if (lifetime.IsCancellationRequested) return;
            if (_active.Count > 0 || _scheduled.HasValue)
            {
                switch (policy)
                {
                    case KeyboardConcurrencyPolicy.IgnoreWhileRunning:
                        return;
                    case KeyboardConcurrencyPolicy.CancelPrevious:
                        CancelActive();
                        break;
                    case KeyboardConcurrencyPolicy.KeepLatest:
                        _pending.Clear();
                        _pending.Enqueue(lifetime);
                        return;
                    case KeyboardConcurrencyPolicy.Queue:
                        if (_pending.Count >= capacity)
                            throw new InvalidOperationException("Async hotkey queue is full.");
                        _pending.Enqueue(lifetime);
                        return;
                }
            }
            source = Begin(lifetime);
        }
        _ = Execute(source);
    }

    private CancellationTokenSource Begin(CancellationToken lifetime)
    {
        var source = lifetime.CanBeCanceled
            ? CancellationTokenSource.CreateLinkedTokenSource(lifetime)
            : new CancellationTokenSource();
        _active.Add(source);
        return source;
    }

    private void ContinueQueue(long ticket)
    {
        CancellationTokenSource? source = null;
        lock (_gate)
        {
            if (_scheduled != ticket) return;
            _scheduled = null;
            while (_pending.TryDequeue(out var lifetime))
            {
                if (lifetime.IsCancellationRequested) continue;
                source = Begin(lifetime);
                break;
            }
        }
        if (source is not null) _ = Execute(source);
    }

    private void RejectSchedule(long ticket)
    {
        lock (_gate)
        {
            // A dispatcher may run the callback and then throw. Never repeat that work
            // or invalidate a newer schedule when reporting the late failure.
            if (_scheduled != ticket) return;
            _scheduled = null;
            _pending.Clear();
        }
    }

    private async Task Execute(CancellationTokenSource source)
    {
        try
        {
            source.Token.ThrowIfCancellationRequested();
            await callback(source.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested) { }
        catch (Exception error) { dispatcher.Report("AsyncHotkey", error); }
        finally
        {
            long? next = null;
            lock (_gate)
            {
                if (_active.Remove(source) && _pending.Count > 0)
                    _scheduled = next = ++_nextTicket;
            }
            source.Dispose();
            if (next is long ticket)
                dispatcher.Dispatch(() => ContinueQueue(ticket), "AsyncHotkey", null, () => RejectSchedule(ticket));
        }
    }
}
