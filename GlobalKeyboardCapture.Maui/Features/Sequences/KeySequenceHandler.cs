using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>
/// Matches ordered key-gesture sequences such as Ctrl+K followed by Ctrl+C.
/// </summary>
public sealed class KeySequenceHandler : IKeyHandler, IDisposable, IContextualResettableKeyHandler
{
    /// <summary>Gets or initializes the UI scheduler and callback error reporter.</summary>
    public KeyboardActionDispatcher Execution { get; init; } = new();
    private long _inputGeneration;
    private readonly SequenceSession _default = new();
    private readonly InputSessionRegistry<SequenceSession> _sessions = new(ClearSession);
    private readonly HashSet<SequenceInvocation> _queued = [];

    /// <summary>Controls sequence progress isolation. Up to 64 active independent sessions are retained.</summary>
    public SequenceIsolationMode Isolation { get; init; }

    private static void ClearSession(SequenceSession session)
    {
        foreach (var registration in session.Entries.Values) ClearProgress(registration);
        session.Source = null;
        session.Origin = default;
        session.Lifetime = default;
    }

    private SequenceSession? Resolve(KeyEventArgs key)
    {
        if (Isolation == SequenceIsolationMode.ResetOnSourceChange) return _default;
        var source = KeyboardSourceId.From(key);
        var id = Isolation switch
        {
            SequenceIsolationMode.PerWindow => source with { Id = null, Connection = 0 },
            SequenceIsolationMode.PerDevice when source.Id.HasValue => source with { Window = 0 },
            _ => source
        };
        if (_sessions.TryGetValue(id, out var existing)) return existing;
        if (_sessions.Full)
        {
            foreach (var pair in _sessions)
                if (pair.Value.Lifetime.IsCancellationRequested || !pair.Value.Entries.Values.Any(HasProgress))
                    _sessions.Remove(pair.Key);
            if (_sessions.Full) return null;
        }
        var session = new SequenceSession();
        foreach (var entry in _sequences.Values) session.Copy(entry);
        _sessions.Add(id, session);
        return session;
    }

    void IContextualResettableKeyHandler.ResetInput(KeyboardInputContext context)
    {
        bool changed = false;
        lock (_lockObject)
        {
            _queued.RemoveWhere(item => item.Matches(context.Matches));
            bool Matches(SequenceSession session)
            {
                if (session.Source is null) return false;
                var key = new KeyEventArgs();
                session.Origin.Restore(key);
                return context.Matches(key);
            }
            if (Matches(_default))
            {
                changed = _sequences.Values.Any(HasProgress);
                ClearSession(_default);
            }
            foreach (var pair in _sessions)
            {
                if (!Matches(pair.Value)) continue;
                changed |= pair.Value.Entries.Values.Any(HasProgress);
                _sessions.Remove(pair.Key);
            }
        }
        if (changed) RaiseProgressChanged();
    }

    /// <inheritdoc/>
    public void ResetInput()
    {
        lock (_lockObject)
        {
            _inputGeneration++;
            _queued.Clear();
            _sessions.Clear();
            ClearSession(_default);
        }
        RaiseProgressChanged();
    }
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(1);

    private readonly object _lockObject = new();
    private Dictionary<string, SequenceRegistration> _sequences => _default.Entries;
    private readonly TimeProvider _timeProvider;
    private readonly SequenceOverlapPolicy _overlapPolicy;
    private readonly SequenceOverlapResolver _overlap;
    private long _nextRegistrationId;
    private long _bindingVersion;
    internal long BindingVersion => Interlocked.Read(ref _bindingVersion);
    private bool _isDisposed;

    /// <summary>Creates a sequence handler using the system clock.</summary>
    public KeySequenceHandler()
        : this(TimeProvider.System, SequenceOverlapPolicy.ExecuteImmediately)
    {
    }

    /// <summary>Creates a sequence handler using the system clock and an overlap policy.</summary>
    /// <param name="overlapPolicy">How strict-prefix sequence overlaps are resolved.</param>
    public KeySequenceHandler(SequenceOverlapPolicy overlapPolicy)
        : this(TimeProvider.System, overlapPolicy)
    {
    }

    /// <summary>Creates a sequence handler using an explicit clock.</summary>
    /// <param name="timeProvider">The clock used to enforce sequence timeouts.</param>
    public KeySequenceHandler(TimeProvider timeProvider)
        : this(timeProvider, SequenceOverlapPolicy.ExecuteImmediately)
    {
    }

    /// <summary>Creates a sequence handler using an explicit clock and overlap policy.</summary>
    /// <param name="timeProvider">The clock used to enforce sequence timeouts.</param>
    /// <param name="overlapPolicy">How strict-prefix sequence overlaps are resolved.</param>
    public KeySequenceHandler(TimeProvider timeProvider, SequenceOverlapPolicy overlapPolicy)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        if (!Enum.IsDefined(overlapPolicy))
            throw new ArgumentOutOfRangeException(nameof(overlapPolicy));
        _overlapPolicy = overlapPolicy;
        _overlap = new SequenceOverlapResolver(_sequences);
    }

    /// <summary>Occurs after sequence progress changes. Subscribers run outside the state lock.</summary>
    public event EventHandler? ProgressChanged;

    /// <summary>Gets how strict-prefix sequence overlaps are resolved.</summary>
    public SequenceOverlapPolicy OverlapPolicy => _overlapPolicy;

    /// <summary>Gets the number of registered key sequences.</summary>
    public int SequenceCount
    {
        get
        {
            lock (_lockObject)
                return _sequences.Count;
        }
    }

    /// <summary>Registers a typed sequence and returns an idempotent removal token.</summary>
    public IDisposable RegisterSequence(
        IReadOnlyList<KeyGesture> sequence,
        Action action,
        TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        ArgumentNullException.ThrowIfNull(action);
        if (sequence.Count < 2)
            throw new ArgumentException("A key sequence requires at least two gestures.", nameof(sequence));

        var effectiveTimeout = timeout ?? DefaultTimeout;
        if (effectiveTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(timeout));

        var gestures = new KeyGesture[sequence.Count];
        for (var i = 0; i < gestures.Length; i++)
        {
            if (sequence[i].Key == KeyboardKey.None)
                throw new ArgumentException("A key sequence cannot contain an empty gesture.", nameof(sequence));
            gestures[i] = sequence[i];
        }

        var key = CreateSequenceKey(gestures);
        var progressChanged = false;
        IDisposable token;
        lock (_lockObject)
        {
            ThrowIfDisposed();
            if (_overlapPolicy == SequenceOverlapPolicy.RejectAmbiguous)
                _overlap.ThrowIfAmbiguous(key, gestures);

            if (_sequences.TryGetValue(key, out var previous))
            {
                progressChanged = HasProgress(previous);
                ClearProgress(previous);
            }

            var registration = new SequenceRegistration(
                ++_nextRegistrationId,
                key,
                gestures,
                action,
                effectiveTimeout);
            _sequences[key] = registration;
            Interlocked.Increment(ref _bindingVersion);
            progressChanged |= RemoveFromSessions(key);
            foreach (var session in _sessions.Values)
                session.Copy(registration);
            token = new SequenceRegistrationToken(this, key, registration.Id);
        }

        if (progressChanged)
            RaiseProgressChanged();
        return token;
    }

    /// <summary>Registers a textual sequence and returns an idempotent removal token.</summary>
    public IDisposable RegisterSequence(
        IReadOnlyList<string> sequence,
        Action action,
        TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        var gestures = new KeyGesture[sequence.Count];
        for (var i = 0; i < gestures.Length; i++)
            gestures[i] = KeyGesture.Parse(sequence[i]);
        return RegisterSequence(gestures, action, timeout);
    }

    /// <summary>Removes a typed key sequence.</summary>
    public bool UnregisterSequence(IReadOnlyList<KeyGesture> sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        var progressChanged = false;
        bool removed;
        lock (_lockObject)
        {
            var key = CreateSequenceKey(sequence);
            SequenceRegistration? registration = null;
            removed = !_isDisposed && _sequences.Remove(key, out registration);
            if (registration is not null)
            {
                progressChanged = HasProgress(registration);
                ClearProgress(registration);
                progressChanged |= RemoveFromSessions(key);
                Interlocked.Increment(ref _bindingVersion);
            }
        }

        if (progressChanged)
            RaiseProgressChanged();
        return removed;
    }

    /// <summary>Removes every registered key sequence.</summary>
    public void ClearSequences()
    {
        var progressChanged = false;
        lock (_lockObject)
        {
            ThrowIfDisposed();
            _inputGeneration++;
            foreach (var registration in _sequences.Values)
            {
                progressChanged |= HasProgress(registration);
                ClearProgress(registration);
            }
            _queued.Clear();
            progressChanged |= _sessions.Values.Any(session => session.Entries.Values.Any(HasProgress));
            _sessions.Clear();
            _sequences.Clear();
            Interlocked.Increment(ref _bindingVersion);
        }

        if (progressChanged)
            RaiseProgressChanged();
    }

    /// <summary>Clears all partial and deferred sequence progress without removing registrations.</summary>
    /// <returns><see langword="true"/> when at least one sequence had pending progress.</returns>
    public bool CancelPendingSequences()
    {
        var changed = false;
        lock (_lockObject)
        {
            ThrowIfDisposed();
            _inputGeneration++;
            _queued.Clear();
            changed = _sessions.Values.Any(session => session.Entries.Values.Any(HasProgress));
            _sessions.Clear();
            foreach (var registration in _sequences.Values)
            {
                changed |= HasProgress(registration);
                ClearProgress(registration);
            }
        }

        if (changed)
            RaiseProgressChanged();
        return changed;
    }

    internal (KeyGesture First, string Name)[] Prefixes()
    {
        lock (_lockObject)
            return _sequences.Values.Select(item => (item.Sequence[0], item.Key)).ToArray();
    }

    /// <summary>Gets a detached snapshot of every registered sequence's current progress.</summary>
    /// <returns>Progress entries in registration order within each retained session.</returns>
    public IReadOnlyList<KeySequenceProgress> GetProgressSnapshot()
    {
        lock (_lockObject)
        {
            ThrowIfDisposed();
            var items = _sessions.Values.Count == 0 ? _sequences.Values.AsEnumerable() :
                _sessions.Values.SelectMany(session => session.Entries.Values);
            var snapshot = new KeySequenceProgress[Math.Max(1, _sessions.Values.Count) * _sequences.Count];
            var index = 0;
            foreach (var registration in items)
            {
                snapshot[index++] = new KeySequenceProgress(
                    string.Join(", ", registration.Sequence),
                    registration.IsCompletionPending
                        ? registration.Sequence.Length
                        : registration.Progress,
                    registration.Sequence.Length,
                    registration.IsCompletionPending,
                    registration.Timeout);
            }
            return snapshot;
        }
    }

    /// <inheritdoc />
    public bool ShouldHandle(KeyEventArgs key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.EventType != KeyboardEventType.KeyDown || key.IsRepeat)
            return false;

        lock (_lockObject)
            return !_isDisposed && _sequences.Count > 0 && KeyGesture.TryFromEvent(key, out _);
    }

    /// <inheritdoc />
    public void HandleKey(KeyEventArgs key)
    {
        ArgumentNullException.ThrowIfNull(key);
        ThrowIfDisposed();
        if (key.EventType != KeyboardEventType.KeyDown
            || key.IsRepeat
            || !KeyGesture.TryFromEvent(key, out var gesture))
        {
            return;
        }

        var timestamp = _timeProvider.GetTimestamp();
        List<SequenceRegistration>? completedActions = null;
        List<SequenceRegistration>? completedRegistrations = null;
        var progressChanged = false;
        long inputGeneration;
        SequenceInvocation? invocation = null;
        lock (_lockObject)
        {
            ThrowIfDisposed();
            var session = Resolve(key);
            if (session is null) return;
            var source = KeyboardSourceId.From(key);
            if (session.Lifetime.IsCancellationRequested ||
                (Isolation == SequenceIsolationMode.ResetOnSourceChange && session.Source.HasValue && session.Source != source))
            {
                progressChanged = session.Entries.Values.Any(HasProgress);
                ClearSession(session);
            }
            session.Lifetime = key.InputLifetime;
            session.Source = source;
            session.Origin = KeyboardInputOrigin.From(key);
            inputGeneration = _inputGeneration;
            foreach (var registration in session.Entries.Values)
            {
                var previousProgress = registration.Progress;
                if (SequenceMatcher.Advance(registration, gesture, timestamp, _timeProvider))
                {
                    completedRegistrations ??= [];
                    completedRegistrations.Add(registration);
                }

                progressChanged |= previousProgress != registration.Progress;
                if (registration.Progress > 0 && registration.Progress < registration.Sequence.Length)
                    SchedulePartialExpiry(registration);
            }

            if (completedRegistrations is not null)
            {
                foreach (var completed in completedRegistrations)
                {
                    completed.Progress = completed.Failure[^1];
                    completed.PartialTimer?.Dispose();
                    completed.PartialTimer = null;
                    if (completed.Progress > 0)
                        SchedulePartialExpiry(completed);
                    if (_overlapPolicy == SequenceOverlapPolicy.PreferLongest)
                        progressChanged |= CancelPendingPrefixes(session, completed.Sequence);
                    if (_overlapPolicy == SequenceOverlapPolicy.PreferLongest
                        && session.Overlap.HasActiveLongerCandidate(completed))
                    {
                        SetPendingCompletion(completed);
                        progressChanged = true;
                        continue;
                    }

                    completedActions ??= [];
                    completedActions.Add(completed);
                }
            }

            if (_overlapPolicy == SequenceOverlapPolicy.PreferLongest)
            {
                foreach (var registration in session.Entries.Values)
                {
                    if (!registration.IsCompletionPending || session.Overlap.HasActiveLongerCandidate(registration))
                        continue;

                    TakePendingCompletion(registration, ref completedActions);
                    progressChanged = true;
                }
            }
            if (completedActions is { Count: > 0 })
            {
                invocation = new(session.Origin, completedActions.Count);
                _queued.Add(invocation);
            }
        }

        if (progressChanged)
            RaiseProgressChanged();

        if (completedActions is not null)
        {
            foreach (var action in completedActions)
            {
                // Resolving a previously deferred prefix must not consume an unrelated key.
                if (DispatchAction(action, inputGeneration, key.InputLifetime, invocation!) && completedRegistrations?.Contains(action) == true)
                    key.Handled = true;
            }
        }
    }

    private void SetPendingCompletion(SequenceRegistration registration)
    {
        registration.PendingTimer?.Dispose();
        registration.IsCompletionPending = true;
        var state = new PendingCompletionState(this, registration, ++registration.TimerGeneration);
        registration.PendingTimer = _timeProvider.CreateTimer(
            static timerState =>
            {
                var pending = (PendingCompletionState)timerState!;
                pending.Owner.CompletePendingAfterTimeout(pending.Registration, pending.Generation);
            },
            state,
            registration.Timeout,
            Timeout.InfiniteTimeSpan);
    }

    private void CompletePendingAfterTimeout(SequenceRegistration registration, long generation)
    {
        SequenceRegistration? action = null;
        ITimer? elapsedTimer = null;
        var changed = false;
        CancellationToken lifetime;
        SequenceInvocation invocation;
        long inputGeneration;
        lock (_lockObject)
        {
            var session = registration.Session ?? _default;
            if (_isDisposed
                || !session.Entries.TryGetValue(registration.Key, out var current)
                || current.Id != registration.Id
                || current.TimerGeneration != generation
                || !current.IsCompletionPending)
            {
                return;
            }

            lifetime = session.Lifetime;
            invocation = new(session.Origin, 1);
            _queued.Add(invocation);
            current.IsCompletionPending = false;
            elapsedTimer = current.PendingTimer;
            current.PendingTimer = null;
            action = current;
            inputGeneration = _inputGeneration;
            changed = true;

            foreach (var candidate in session.Entries.Values)
            {
                if (!SequenceOverlapResolver.IsStrictPrefix(current.Sequence, candidate.Sequence))
                    continue;
                changed |= HasProgress(candidate);
                ClearProgress(candidate);
            }
        }

        elapsedTimer?.Dispose();
        if (changed)
            RaiseProgressChanged();
        DispatchAction(action, inputGeneration, lifetime, invocation);
    }

    private bool CancelPendingPrefixes(SequenceSession session, IReadOnlyList<KeyGesture> completedSequence)
    {
        var changed = false;
        foreach (var registration in session.Entries.Values)
        {
            if (!registration.IsCompletionPending
                || !SequenceOverlapResolver.IsStrictPrefix(registration.Sequence, completedSequence))
            {
                continue;
            }

            ClearProgress(registration);
            changed = true;
        }
        return changed;
    }

    private static void TakePendingCompletion(
        SequenceRegistration registration,
        ref List<SequenceRegistration>? completedActions)
    {
        registration.IsCompletionPending = false;
        registration.PendingTimer?.Dispose();
        registration.PendingTimer = null;
        completedActions ??= [];
        completedActions.Add(registration);
    }

    private static bool HasProgress(SequenceRegistration registration) =>
        registration.Progress > 0 || registration.IsCompletionPending;

    private static void ClearProgress(SequenceRegistration registration)
    {
        registration.TimerGeneration++;
        registration.PartialTimer?.Dispose();
        registration.PartialTimer = null;
        registration.Progress = 0;
        registration.IsCompletionPending = false;
        registration.PendingTimer?.Dispose();
        registration.PendingTimer = null;
    }

    private void RaiseProgressChanged()
    {
        var subscriber = ProgressChanged;
        if (subscriber is null)
            return;

        Execution.Dispatch(() =>
        {
            foreach (EventHandler observer in subscriber.GetInvocationList())
                Execution.Invoke(() => observer(this, EventArgs.Empty), "SequenceProgress");
        }, "SequenceProgress");
    }

    private bool DispatchAction(SequenceRegistration registration, long generation, CancellationToken lifetime, SequenceInvocation invocation)
    {
        bool Release()
        {
            if (!_queued.Contains(invocation)) return false;
            if (--invocation.Remaining == 0) _queued.Remove(invocation);
            return true;
        }
        return Execution.Dispatch(registration.Action, "SequenceAction", () =>
        {
            lock (_lockObject) return Release() && !lifetime.IsCancellationRequested && !_isDisposed && generation == _inputGeneration
                && _sequences.TryGetValue(registration.Key, out var current) && current.Id == registration.Id;
        }, () => { lock (_lockObject) Release(); });
    }

    private void SchedulePartialExpiry(SequenceRegistration registration)
    {
        registration.PartialTimer?.Dispose();
        var timestamp = registration.LastTimestamp;
        var generation = ++registration.PartialGeneration;
        registration.PartialTimer = _timeProvider.CreateTimer(_ =>
        {
            lock (_lockObject)
            {
                if (_isDisposed || registration.PartialGeneration != generation
                    || registration.LastTimestamp != timestamp || registration.Progress == 0)
                    return;
                registration.Progress = 0;
                registration.PartialTimer?.Dispose();
                registration.PartialTimer = null;
            }
            RaiseProgressChanged();
        }, null, registration.Timeout, Timeout.InfiniteTimeSpan);
    }

    private static string CreateSequenceKey(IReadOnlyList<KeyGesture> sequence)
    {
        if (sequence.Count == 0)
            return string.Empty;

        return string.Join('\u001F', sequence);
    }

    internal void UnregisterSequence(string key, long registrationId)
    {
        var progressChanged = false;
        lock (_lockObject)
        {
            if (_sequences.TryGetValue(key, out var current) && current.Id == registrationId)
            {
                progressChanged = HasProgress(current);
                ClearProgress(current);
                _sequences.Remove(key);
                progressChanged |= RemoveFromSessions(key);
                Interlocked.Increment(ref _bindingVersion);
            }
        }
        if (progressChanged)
            RaiseProgressChanged();
    }

    private bool RemoveFromSessions(string key)
    {
        var changed = false;
        foreach (var session in _sessions.Values)
        {
            if (!session.Entries.Remove(key, out var item)) continue;
            changed |= HasProgress(item);
            ClearProgress(item);
        }
        return changed;
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
    }

    /// <summary>Clears every sequence and prevents further registration.</summary>
    public void Dispose()
    {
        lock (_lockObject)
        {
            if (_isDisposed)
                return;
            foreach (var registration in _sequences.Values)
                ClearProgress(registration);
            _queued.Clear();
            _sessions.Clear();
            _sequences.Clear();
            Interlocked.Increment(ref _bindingVersion);
            _isDisposed = true;
        }

        GC.SuppressFinalize(this);
    }
}
