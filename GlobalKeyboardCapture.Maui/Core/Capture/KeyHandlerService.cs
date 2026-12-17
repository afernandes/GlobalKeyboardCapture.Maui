using System.Runtime.CompilerServices;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using Microsoft.Extensions.Logging;

namespace GlobalKeyboardCapture.Maui.Core.Services;

/// <inheritdoc cref="IKeyHandlerService"/>
public sealed class KeyHandlerService : IKeyHandlerService, IKeyboardCaptureStateProvider, IKeyboardBindingInspector, IDisposable, IAsyncDisposable
{
    private readonly object _lockObject = new();
    private readonly KeyboardEventPipeline _pipeline;
    private CaptureScope[] _routingScopes = [];
    private readonly HandlerRegistry _registry = new();
    private long _generation;
    private readonly IPlatformKeyHandler _platformHandler;
    private readonly ILogger<KeyHandlerService> _logger;
    private readonly CaptureSettings _options;
    private readonly HashSet<long> _activeSuspensions = [];
    private readonly PlatformViewRegistry _platformViews;
    private long _nextPlatformViewRegistrationId;
    private long _nextSuspensionId;
    private bool _isDisposed;
    private Task _shutdown = Task.CompletedTask;
    private readonly TaskCompletionSource _disposeCompleted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly HashSet<Task> _retiringWorkers = [];

    /// <inheritdoc/>
    public event EventHandler<KeyboardDiagnosticEventArgs>? DiagnosticEvent;

    /// <summary>Gets service attachment status separately from declared native capabilities.</summary>
    public KeyboardCaptureState CaptureState
    {
        get
        {
            lock (_lockObject) return new KeyboardCaptureState
            {
                IsEnabled = !_isDisposed && _activeSuspensions.Count == 0,
                AttachedViews = _platformViews.Count,
                Capabilities = _platformHandler.Capabilities
            };
        }
    }

    /// <summary>Gets a detached snapshot of active bindings exposed by registered providers.</summary>
    public IReadOnlyList<KeyBinding> GetRegisteredBindings()
    {
        HandlerRegistration[] registrations;
        lock (_lockObject) registrations = _registry.Snapshot;
        var bindings = new List<KeyBinding>();
        foreach (var entry in registrations)
            if (entry.Active && entry.Scope is not { IsEnabled: false } && entry.Handler is IKeyBindingProvider provider)
                bindings.AddRange(provider.RegisteredBindings);
        return bindings;
    }

    /// <summary>Reports potential overlaps across active command handlers. Device-filter intersection is not inferred.</summary>
    public IReadOnlyList<KeyboardBindingConflict> GetBindingConflicts()
    {
        HandlerRegistration[] registrations;
        lock (_lockObject) registrations = _registry.Snapshot;
        return KeyboardBindingInspector.Inspect(registrations);
    }

    /// <inheritdoc/>
    public bool IsInitialized
    {
        get
        {
            lock (_lockObject)
            {
                return !_isDisposed && _platformViews.Count > 0;
            }
        }
    }

    /// <inheritdoc/>
    public int PlatformViewCount
    {
        get
        {
            lock (_lockObject)
            {
                return _platformViews.Count;
            }
        }
    }

    /// <inheritdoc/>
    public int HandlerCount
    {
        get
        {
            lock (_lockObject)
            {
                return _registry.Snapshot.Length;
            }
        }
    }

    /// <inheritdoc/>
    public bool IsCapturing
    {
        get
        {
            lock (_lockObject)
            {
                return !_isDisposed && _platformViews.Count > 0 && _activeSuspensions.Count == 0;
            }
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<IKeyHandler> Handlers
    {
        get
        {
            lock (_lockObject)
            {
                var handlers = new IKeyHandler[_registry.Snapshot.Length];
                for (var index = 0; index < handlers.Length; index++)
                    handlers[index] = _registry.Snapshot[index].Handler;
                return handlers;
            }
        }
    }

    /// <summary>Creates a service with default options.</summary>
    /// <param name="platformHandler">The native keyboard adapter.</param>
    /// <param name="logger">The service logger.</param>
    public KeyHandlerService(
        IPlatformKeyHandler platformHandler,
        ILogger<KeyHandlerService> logger)
        : this(platformHandler, logger, new KeyHandlerOptions())
    {
    }

    /// <summary>Creates a service with explicit options.</summary>
    /// <param name="platformHandler">The native keyboard adapter.</param>
    /// <param name="logger">The service logger.</param>
    /// <param name="options">Capture and dispatch options.</param>
    public KeyHandlerService(
        IPlatformKeyHandler platformHandler,
        ILogger<KeyHandlerService> logger,
        KeyHandlerOptions options)
    {
        _platformHandler = platformHandler ?? throw new ArgumentNullException(nameof(platformHandler));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _options = options?.Snapshot() ?? throw new ArgumentNullException(nameof(options));
        _pipeline = new KeyboardEventPipeline(_options, _logger, TryEnqueue, ReportIgnoredEvent);
        _platformViews = new PlatformViewRegistry(_logger);
        _platformHandler.ConfigureHandler(HandleKeyPress);
        if (_options.EnableDiagnostics)
            _platformHandler.ConfigureDiagnostics(ReportDiagnostic);
    }

    /// <inheritdoc/>
    public void Initialize(object platformView)
    {
        ArgumentNullException.ThrowIfNull(platformView);
        ThrowIfDisposed();

        lock (_lockObject)
        {
            ThrowIfDisposed();
            if (_platformViews.TryGetValue(platformView, out var existing))
            {
                existing.IsPermanent = true;
                return;
            }

            try
            {
                PrepareForPlatformViewAttachment();
                _platformHandler.Attach(platformView);
                _platformViews.Add(
                    platformView,
                    new PlatformViewRegistration(
                        ++_nextPlatformViewRegistrationId,
                        platformView,
                        isPermanent: true,
                        leaseCount: 0));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize platform handler");
                throw;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void HandleKeyPress(KeyEventArgs key)
    {
        ArgumentNullException.ThrowIfNull(key);

        var metricsEnabled = _options.EnableMetrics;
        if (metricsEnabled)
            KeyboardMetricsRecorder.RecordEventReceived(key.IsRepeat);

        HandlerRegistration[] currentHandlers;
        CaptureScope[] routingScopes;
        long generation;
        var isSuspended = false;
        lock (_lockObject)
        {
            // Silent early-return: this runs on the platform input thread and may be
            // invoked for events already in flight after Dispose. Throwing here would
            // crash the platform input pipeline.
            if (_isDisposed) return;
            isSuspended = _activeSuspensions.Count > 0;
            generation = _generation;
            currentHandlers = _options.EnableDiagnostics || metricsEnabled
                ? _registry.Snapshot : _registry.Select(key.Device?.Id);
            routingScopes = _routingScopes;
            key.InputLifetime = _platformViews.Lifetime(key.WindowId);
            if (key.InputLifetime.IsCancellationRequested) return;
        }

        if (isSuspended)
        {
            if (metricsEnabled)
                KeyboardMetricsRecorder.RecordEventIgnored();
            if (_options.EnableDiagnostics)
            {
                ReportDiagnostic(KeyboardDiagnosticEventArgs.FromKeyEvent(
                    key,
                    KeyboardDiagnosticStage.Ignored,
                    "Capture is suspended."));
            }
            return;
        }

        if ((_options.FocusPolicy == KeyboardFocusPolicy.IgnoreTextInput
                && key.FocusKind is KeyboardFocusKind.Text or KeyboardFocusKind.Password)
            || (_options.FocusPolicy == KeyboardFocusPolicy.IgnorePasswordInput
                && key.FocusKind == KeyboardFocusKind.Password))
        {
            if (metricsEnabled) KeyboardMetricsRecorder.RecordEventIgnored();
            if (_options.FocusInterruption == FocusInterruptionPolicy.ResetPartialInput)
                KeyboardEventPipeline.Interrupt(currentHandlers, key);
            return;
        }

        if (key.EventType == KeyboardEventType.KeyUp && !_options.CaptureKeyUp)
        {
            if (metricsEnabled)
                KeyboardMetricsRecorder.RecordEventIgnored();
            ReportIgnoredEvent(key, "Key-up events are disabled.");
            return;
        }

        if (key.IsRepeat && !_options.AllowKeyRepeat)
        {
            if (metricsEnabled)
                KeyboardMetricsRecorder.RecordEventIgnored();
            ReportIgnoredEvent(key, "Auto-repeat events are disabled.");
            return;
        }

        if (_options.EnableDiagnostics)
            ReportDiagnostic(KeyboardDiagnosticEventArgs.FromKeyEvent(key));

        if (metricsEnabled)
            KeyboardMetricsRecorder.RecordEventDispatched();

        _pipeline.Dispatch(currentHandlers, key, generation, ref _generation, ScopeRoute.Select(routingScopes, key));
    }

    private bool TryEnqueue(HandlerRegistration registration, KeyEventArgs key, long generation)
    {
        lock (_lockObject)
        {
            return !_isDisposed && generation == _generation && _activeSuspensions.Count == 0
                && registration.Active && registration.Scope is not { IsEnabled: false }
                && registration.Queue?.TryEnqueue(key) == true;
        }
    }

    /// <inheritdoc/>
    public IDisposable RegisterHandler(IKeyHandler handler, int priority = 0)
        => RegisterHandler(handler, priority, scope: null, deviceFilter: null);

    /// <inheritdoc/>
    public IDisposable RegisterHandler(
        IKeyHandler handler,
        KeyboardDeviceFilter deviceFilter,
        int priority = 0)
    {
        ArgumentNullException.ThrowIfNull(deviceFilter);
        return RegisterHandler(handler, priority, scope: null, deviceFilter);
    }

    internal IDisposable RegisterHandler(
        IKeyHandler handler,
        int priority,
        CaptureScope? scope,
        KeyboardDeviceFilter? deviceFilter)
    {
        ArgumentNullException.ThrowIfNull(handler);

        lock (_lockObject)
        {
            ThrowIfDisposed();

            var registration = _registry.GetOrAdd(handler, priority, scope, deviceFilter, out var added);
            if (!added) return new HandlerRegistrationToken(this, registration.Id);
            if (handler is IAsyncKeyHandler asyncHandler)
                registration.Queue = new AsyncKeyboardQueue(_options.AsyncQueueCapacity,
                    (snapshot, token) => ExecuteIfActive(registration, asyncHandler, snapshot, token),
                    exception => _logger.LogError(exception, "Asynchronous queue failed"));
            return new HandlerRegistrationToken(this, registration.Id);
        }
    }

    private void ReportIgnoredEvent(KeyEventArgs key, string reason)
    {
        if (_options.EnableDiagnostics)
        {
            ReportDiagnostic(KeyboardDiagnosticEventArgs.FromKeyEvent(
                key,
                KeyboardDiagnosticStage.Ignored,
                reason));
        }
    }

    private async Task ExecuteAsyncHandler(
        IAsyncKeyHandler handler,
        KeyEventArgs snapshot,
        CancellationToken cancellationToken)
    {
        var metricsEnabled = _options.EnableMetrics;
        var startedTimestamp = metricsEnabled
            ? System.Diagnostics.Stopwatch.GetTimestamp()
            : 0L;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await handler.HandleKeyAsync(snapshot, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug("Asynchronous keyboard handler canceled during service shutdown");
        }
        catch (Exception exception)
        {
            if (metricsEnabled)
                KeyboardMetricsRecorder.RecordHandlerError();
            _logger.LogError(exception, "Asynchronous handler failed to process key event");
        }
        finally
        {
            if (metricsEnabled)
                KeyboardMetricsRecorder.RecordHandlerDuration(startedTimestamp);
        }
    }

    private Task ExecuteIfActive(HandlerRegistration registration, IAsyncKeyHandler handler,
        KeyEventArgs snapshot, CancellationToken token)
    {
        lock (_lockObject)
        {
            if (_isDisposed || snapshot.InputLifetime.IsCancellationRequested || _activeSuspensions.Count > 0 || !registration.Active
                || registration.Scope is { IsEnabled: false }) return Task.CompletedTask;
        }
        return ExecuteAsyncHandler(handler, snapshot, token);
    }

    /// <inheritdoc/>
    public IDisposable AttachPlatformView(object platformView)
    {
        ArgumentNullException.ThrowIfNull(platformView);

        lock (_lockObject)
        {
            ThrowIfDisposed();

            if (_platformViews.TryGetValue(platformView, out var existing))
            {
                existing.LeaseCount++;
                return new PlatformViewLease(this, platformView, existing.Id);
            }

            try
            {
                PrepareForPlatformViewAttachment();
                _platformHandler.Attach(platformView);
                var registration = new PlatformViewRegistration(
                    ++_nextPlatformViewRegistrationId,
                    platformView,
                    isPermanent: false,
                    leaseCount: 1);
                _platformViews.Add(platformView, registration);
                return new PlatformViewLease(this, platformView, registration.Id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to attach platform handler");
                throw;
            }
        }
    }

    /// <inheritdoc/>
    public bool DetachPlatformView(object platformView)
    {
        if (platformView is null)
            return false;

        lock (_lockObject)
        {
            if (_isDisposed || !_platformViews.Remove(platformView))
                return false;

            try
            {
                _platformHandler.Detach(platformView);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to detach platform handler");
                throw;
            }

            return true;
        }
    }

    private void PrepareForPlatformViewAttachment()
    {
        if (_platformHandler.SupportsMultiplePlatformViews || _platformViews.Count == 0)
            return;

        foreach (var registration in _platformViews.Values)
        {
            try
            {
                _platformHandler.Detach(registration.PlatformView);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Failed to detach a previous platform view during rebind");
            }
        }

        _platformViews.Clear();
    }

    internal void ReleasePlatformView(object platformView, long registrationId)
    {
        lock (_lockObject)
        {
            if (_isDisposed
                || !_platformViews.TryGetValue(platformView, out var registration)
                || registration.Id != registrationId)
            {
                return;
            }

            if (registration.LeaseCount > 0)
                registration.LeaseCount--;

            if (registration.IsPermanent || registration.LeaseCount > 0)
                return;

            _platformViews.Remove(platformView);
            try
            {
                _platformHandler.Detach(platformView);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to release platform-view attachment");
            }
        }
    }

    /// <inheritdoc/>
    public bool UnregisterHandler(IKeyHandler handler)
    {
        if (handler == null) return false;

        HandlerRegistration[] removed;
        lock (_lockObject)
        {
            if (_isDisposed) return false;
            removed = _registry.Snapshot.Where(registration => ReferenceEquals(registration.Handler, handler)).ToArray();
            TrackRemoval(removed);
        }
        foreach (var registration in removed) Retire(registration);
        return removed.Length > 0;
    }

    /// <inheritdoc/>
    public IDisposable SuspendCapture()
    {
        HandlerRegistration[] registrations;
        long suspensionId;
        lock (_lockObject)
        {
            ThrowIfDisposed();
            suspensionId = ++_nextSuspensionId;
            _activeSuspensions.Add(suspensionId);
            Interlocked.Increment(ref _generation);
            registrations = _registry.Snapshot;
        }
        foreach (var registration in registrations) ResetRegistration(registration);
        return new SuspensionToken(this, suspensionId);
    }

    /// <inheritdoc/>
    public void ResumeCapture()
    {
        lock (_lockObject)
        {
            ThrowIfDisposed();
            _activeSuspensions.Clear();
        }
    }

    /// <inheritdoc/>
    public IKeyboardCaptureScope CreateScope(string? name = null, bool isEnabled = true)
        => CreateScopeCore(name, isEnabled, deviceFilter: null);

    /// <inheritdoc/>
    public IKeyboardCaptureScope CreateScope(
        KeyboardDeviceFilter deviceFilter,
        string? name = null,
        bool isEnabled = true)
    {
        ArgumentNullException.ThrowIfNull(deviceFilter);
        return CreateScopeCore(name, isEnabled, deviceFilter);
    }

    private IKeyboardCaptureScope CreateScopeCore(
        string? name,
        bool isEnabled,
        KeyboardDeviceFilter? deviceFilter)
    {
        lock (_lockObject)
        {
            ThrowIfDisposed();
            return new CaptureScope(this, name, isEnabled, deviceFilter);
        }
    }

    internal void UnregisterHandler(long registrationId)
    {
        HandlerRegistration? removed;
        lock (_lockObject)
        {
            if (_isDisposed) return;
            removed = _registry.Find(registrationId);
            if (removed is not null) TrackRemoval([removed]);
        }
        if (removed is not null) Retire(removed);
    }

    private void ResetRegistration(HandlerRegistration registration)
    {
        registration.Queue?.Reset();
        if (registration.Handler is IResettableKeyHandler resettable)
        {
            try { resettable.ResetInput(); }
            catch (Exception exception) { _logger.LogError(exception, "Input reset failed"); }
        }
    }

    // Called under the registry lock. Publish worker ownership before cancellation can run user code.
    private void TrackRemoval(HandlerRegistration[] removed)
    {
        if (removed.Length == 0) return;
        foreach (var registration in removed)
        {
            registration.Active = false;
            if (registration.Queue is { } queue) _retiringWorkers.Add(queue.Completion);
        }
        _registry.RemoveInactive();
    }

    private void Retire(HandlerRegistration registration)
    {
        ResetRegistration(registration);
        if (registration.Queue is not { } queue) return;
        queue.Stop();
        _ = queue.Completion.ContinueWith(completed =>
        {
            lock (_lockObject) _retiringWorkers.Remove(completed);
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    internal CancellationToken InputLifetime(long id)
    {
        lock (_lockObject) return _platformViews.Lifetime(id);
    }

    internal void TrackChild(CaptureScope child)
    {
        lock (_lockObject)
        {
            ThrowIfDisposed();
            if (child.Mode is CaptureScopeMode.Exclusive or CaptureScopeMode.Bubble)
                _routingScopes = [.. _routingScopes, child];
        }
    }

    internal void ResetScope(CaptureScope scope)
    {
        HandlerRegistration[] registrations;
        lock (_lockObject) registrations = _registry.Snapshot.Where(item => item.Scope?.IsWithin(scope) == true).ToArray();
        foreach (var registration in registrations) ResetRegistration(registration);
    }

    internal void RemoveScope(CaptureScope scope)
    {
        HandlerRegistration[] registrations;
        lock (_lockObject)
        {
            if (scope.Mode is CaptureScopeMode.Exclusive or CaptureScopeMode.Bubble)
                _routingScopes = Array.FindAll(_routingScopes, candidate => candidate != scope);
            registrations = _registry.Snapshot.Where(item => ReferenceEquals(item.Scope, scope)).ToArray();
            TrackRemoval(registrations);
        }
        foreach (var registration in registrations) Retire(registration);
    }

    internal void ResumeCapture(long suspensionId)
    {
        lock (_lockObject)
        {
            if (_isDisposed) return;
            _activeSuspensions.Remove(suspensionId);
        }
    }

    private void ReportDiagnostic(KeyboardDiagnosticEventArgs diagnostic)
    {
        if (!_options.EnableDiagnostics)
            return;

        if (!_options.IncludeSensitiveDiagnosticData)
            diagnostic = new KeyboardDiagnosticEventArgs(diagnostic.Stage, diagnostic.Platform, null,
                nativeAction: diagnostic.NativeAction, repeatCount: diagnostic.RepeatCount,
                reason: diagnostic.Reason, timestamp: diagnostic.Timestamp);

        _logger.LogInformation(
            "Keyboard event {Stage}: Platform={Platform}, Key={NormalizedKey}, NativeKeyCode={NativeKeyCode}, ScanCode={ScanCode}, Action={Action}, Flags={Flags}, Repeat={RepeatCount}, DeviceId={DeviceId}, Reason={Reason}",
            diagnostic.Stage,
            diagnostic.Platform,
            diagnostic.NormalizedKey,
            diagnostic.NativeKeyCode,
            diagnostic.NativeScanCode,
            diagnostic.NativeAction,
            diagnostic.NativeFlags,
            diagnostic.RepeatCount,
            diagnostic.Device?.Id,
            diagnostic.Reason);

        try
        {
            if (DiagnosticEvent is { } handlers)
                foreach (EventHandler<KeyboardDiagnosticEventArgs> handler in handlers.GetInvocationList())
                {
                    try { handler(this, diagnostic); }
                    catch (Exception exception) { _logger.LogError(exception, "A diagnostic subscriber failed"); }
                }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "A keyboard diagnostic subscriber failed");
        }
    }

    private void ThrowIfDisposed()
    {
        if (_isDisposed)
        {
            throw new ObjectDisposedException(nameof(KeyHandlerService));
        }
    }

    #region IDisposable Implementation

    /// <summary>Stops native capture and releases all registrations and attachments.</summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    private void Dispose(bool disposing)
    {
        var shouldDispose = false;
        HandlerRegistration[] registrations;
        lock (_lockObject)
        {
            if (_isDisposed)
                return;
            _isDisposed = true;
            _routingScopes = [];
            shouldDispose = disposing;
            registrations = _registry.Snapshot;
            Interlocked.Increment(ref _generation);
            TrackRemoval(registrations);
            _activeSuspensions.Clear();
            _platformViews.Clear();
        }

        if (!shouldDispose)
            return;

        foreach (var registration in registrations) Retire(registration);
        lock (_lockObject) _shutdown = Task.WhenAll(_retiringWorkers);

        try
        {
            _platformHandler.Cleanup();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during service disposal");
        }
        finally { _disposeCompleted.TrySetResult(); }
    }

    #endregion

    /// <summary>Stops capture and waits for cooperative asynchronous handlers to finish.</summary>
    public async ValueTask DisposeAsync()
    {
        Dispose();
        await _disposeCompleted.Task.ConfigureAwait(false);
        await _shutdown.ConfigureAwait(false);
    }
}
