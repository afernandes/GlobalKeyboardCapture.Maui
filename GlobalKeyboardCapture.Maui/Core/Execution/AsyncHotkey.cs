namespace GlobalKeyboardCapture.Maui.Core.Execution;

internal sealed class AsyncHotkey(
    Func<CancellationToken, Task> callback,
    KeyboardConcurrencyPolicy policy,
    int capacity,
    KeyboardActionDispatcher dispatcher)
{
    private readonly object _gate = new();
    private readonly HashSet<CancellationTokenSource> _active = [];
    private int _pending;
    private long _generation;
    private bool _scheduled;

    public void Reset()
    {
        lock (_gate)
        {
            _generation++;
            CancelActive();
        }
    }

    private void CancelActive()
    {
        _pending = 0;
        _scheduled = false;
        foreach (var source in _active) _ = ObserveCancellation(source.CancelAsync());
        _active.Clear();
    }

    private async Task ObserveCancellation(Task cancellation)
    {
        try { await cancellation.ConfigureAwait(false); }
        catch (Exception error) { dispatcher.Report("HotkeyCancellation", error); }
    }

    public void Invoke() => Start(null);

    private void Start(long? expectedGeneration)
    {
        CancellationTokenSource source;
        long generation;
        lock (_gate)
        {
            if (expectedGeneration.HasValue && expectedGeneration != _generation) return;
            if (expectedGeneration.HasValue) _scheduled = false;
            if (_active.Count > 0 || _scheduled)
            {
                switch (policy)
                {
                    case KeyboardConcurrencyPolicy.IgnoreWhileRunning:
                        return;
                    case KeyboardConcurrencyPolicy.CancelPrevious:
                        CancelActive();
                        break;
                    case KeyboardConcurrencyPolicy.KeepLatest:
                        _pending = 1;
                        return;
                    case KeyboardConcurrencyPolicy.Queue:
                        if (_pending < capacity) _pending++;
                        else throw new InvalidOperationException("Async hotkey queue is full.");
                        return;
                }
            }
            source = new CancellationTokenSource();
            _active.Add(source);
            generation = _generation;
        }
        _ = Execute(source, generation);
    }

    private async Task Execute(CancellationTokenSource source, long generation)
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
            bool again;
            lock (_gate)
            {
                again = _active.Remove(source) && _pending > 0;
                if (again)
                {
                    _scheduled = true;
                    _pending--;
                }
            }
            source.Dispose();
            if (again) dispatcher.Dispatch(() => Start(generation), "AsyncHotkey");
        }
    }
}
