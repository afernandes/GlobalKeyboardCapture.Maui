namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Schedules actions and isolates failures from the native and UI event loops.</summary>
public sealed class KeyboardActionDispatcher
{
    /// <summary>Measures actual scheduled callback execution, independently of native handler scheduling.</summary>
    public bool EnableMetrics { get; init; }
    private readonly IKeyboardDispatcher _dispatcher;

    /// <summary>Creates a dispatcher using the MAUI main thread.</summary>
    public KeyboardActionDispatcher() : this(new MainThreadKeyboardDispatcher()) { }

    /// <summary>Creates a dispatcher using an explicit scheduling context.</summary>
    public KeyboardActionDispatcher(IKeyboardDispatcher dispatcher) =>
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));

    /// <summary>Raised for consumer failures. Subscriber failures are isolated.</summary>
    public event EventHandler<KeyboardActionError>? Failed;

    /// <summary>Schedules an action, optionally checking its validity when execution starts.</summary>
    public void Dispatch(Action action, string operation, Func<bool>? isCurrent = null) =>
        Dispatch(action, operation, isCurrent, null);

    /// <summary>Attempts to schedule work. Returns false only when dispatch fails before the callback starts.</summary>
    /// <remarks>Acceptance does not guarantee successful execution or that the optional guard will pass.</remarks>
    public bool TryDispatch(Action action, string operation, Func<bool>? isCurrent = null) =>
        Dispatch(action, operation, isCurrent, null);

    internal bool Dispatch(Action action, string operation, Func<bool>? isCurrent, Action? rejected)
    {
        ArgumentNullException.ThrowIfNull(action);
        var state = 0;
        try
        {
            _dispatcher.Dispatch(() =>
            {
                if (Interlocked.CompareExchange(ref state, 1, 0) != 0) return;
                Invoke(() =>
                {
                    if (isCurrent is null || isCurrent()) action();
                }, operation);
            });
            return true;
        }
        catch (Exception exception)
        {
            var accepted = Interlocked.CompareExchange(ref state, -1, 0) == 1;
            if (!accepted) rejected?.Invoke();
            Report(operation, exception);
            return accepted;
        }
    }

    /// <summary>Invokes a synchronous callback and reports errors without rethrowing.</summary>
    public void Invoke(Action action, string operation)
    {
        var started = EnableMetrics ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        try { action(); }
        catch (Exception exception)
        {
            if (EnableMetrics) Services.KeyboardMetricsRecorder.RecordActionError();
            Report(operation, exception);
        }
        finally
        {
            if (EnableMetrics) Services.KeyboardMetricsRecorder.RecordActionDuration(started);
        }
    }

    internal void Report(string operation, Exception exception)
    {
        var error = new KeyboardActionError(operation, exception);
        if (Failed is not { } handlers) return;
        foreach (EventHandler<KeyboardActionError> handler in handlers.GetInvocationList())
        {
            try { handler(this, error); }
            catch (Exception) { /* An error observer must never break input dispatch. */ }
        }
    }
}
