using System.Runtime.CompilerServices;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using Microsoft.Extensions.Logging;

namespace GlobalKeyboardCapture.Maui.Core.Services;

/// <inheritdoc cref="IKeyHandlerService"/>
public sealed class KeyHandlerService : IKeyHandlerService, IKeyboardCaptureStateProvider, IKeyboardBindingCatalog, IKeyboardRouting, IKeyboardHealth, IKeyboardHealthDetails, IDisposable, IAsyncDisposable
{
    private readonly RegistrationCoordinator _registrations;

    /// <inheritdoc/>
    public KeyboardHealthDetails GetDetailedSnapshot() => _health.Details(GetSnapshot(), _options.AsyncQueueCapacity);

    private readonly CaptureHealth _health = new();

    /// <inheritdoc/>
    public KeyboardHealthSnapshot GetSnapshot()
    {
        lock (_lockObject)
            return _health.Snapshot(_registry.Snapshot, _isDisposed, _activeSuspensions.Count > 0,
                _platformViews.Count, TemporaryCaptures.Count);
    }

    private readonly object _lockObject = new();
    private readonly KeyboardEventPipeline _pipeline;
    private readonly ScopeRouter _router = new();
    private readonly HandlerRegistry _registry = new();
    private long _generation;
    private readonly IPlatformKeyHandler _platformHandler;
    private readonly ILogger<KeyHandlerService> _logger;
    private readonly CaptureSettings _options;
    private readonly HashSet<long> _activeSuspensions = [];
    private readonly CaptureLifecycle _platformViews;
    private long _nextSuspensionId;
    private bool _isDisposed;
    private Task _shutdown = Task.CompletedTask;
    private readonly TaskCompletionSource _disposeCompleted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CaptureDiagnostics _diagnostics;
    private readonly InputInterruptionCoordinator _interruptions;
    private readonly AsyncHandlerCoordinator _workers = new();
    internal TemporaryCaptureCoordinator TemporaryCaptures { get; } = new();
    private IKeyboardDeviceService? _devices;

    internal KeyboardDeviceInfo? ConnectedDevice(int id) => _devices?.Devices.FirstOrDefault(d => d.Id == id);

    internal void ObserveDevices(IKeyboardDeviceService devices)
    {
        _devices = devices;
        devices.DeviceDisconnected += OnDisconnected;
    }

    private void OnDisconnected(object? sender, KeyboardDeviceInfo device)
    {
        HandlerRegistration[] registrations;
        lock (_lockObject) registrations = _registry.Snapshot;
        foreach (var entry in registrations)
            if (entry.Active && entry.Handler is IContextualResettableKeyHandler)
                _interruptions.Reset(entry, InputResetReason.DeviceDisconnected, key =>
                    key.Device?.Id == device.Id && key.Device.ConnectionId == device.ConnectionId);
    }

    /// <inheritdoc/>
    public event EventHandler<KeyboardDiagnosticEventArgs>? DiagnosticEvent
    {
        add => _diagnostics.DiagnosticEvent += value;
        remove => _diagnostics.DiagnosticEvent -= value;
    }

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
    public IReadOnlyList<KeyboardBindingCandidate> FindBindings(KeyBinding binding, KeyboardDeviceFilter? filter = null)
    {
        HandlerRegistration[] registrations;
        lock (_lockObject) registrations = _registry.Snapshot;
        return KeyboardBindingIndex.Get(registrations).Find(binding, filter);
    }

    /// <inheritdoc/>
    public IReadOnlyList<KeyboardRouteDecision> Explain(KeyBinding binding, KeyEventArgs origin)
    {
        ArgumentNullException.ThrowIfNull(origin);
        HandlerRegistration[] entries;
        CaptureScope[] scopes;
        KeyboardRouteReason? excluded;
        lock (_lockObject)
        {
            entries = _registry.Snapshot;
            scopes = _router.Snapshot;
            excluded = !IsCapturing ? KeyboardRouteReason.Inactive :
                _options.ExcludesFocus(origin) ? KeyboardRouteReason.FocusExcluded :
                (origin.IsRepeat && !_options.AllowKeyRepeat || origin.EventType == KeyboardEventType.KeyUp && !_options.CaptureKeyUp)
                    ? KeyboardRouteReason.EventExcluded : null;
        }
        return KeyboardBindingInspector.Explain(entries, KeyboardRoutingPlan.Select(scopes, origin), binding, origin, excluded);
    }

    /// <inheritdoc/>
    public IReadOnlyList<KeyboardBindingConflict> AnalyzeConflicts(KeyEventArgs? origin = null)
    {
        HandlerRegistration[] registrations;
        CaptureScope[] routes;
        lock (_lockObject)
        {
            registrations = _registry.Snapshot;
            routes = _router.Snapshot;
        }
        return KeyboardBindingInspector.Inspect(registrations, true, _options.StopOnHandled, origin,
            origin is null ? default : KeyboardRoutingPlan.Select(routes, origin));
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
        _diagnostics = new CaptureDiagnostics(_options, _logger, this);
        _interruptions = new InputInterruptionCoordinator(_logger, _health.Interrupted);
        _registrations = new(this, _registry, _health, _options, _logger, _workers, _interruptions, ExecuteIfActive);
        _pipeline = new KeyboardEventPipeline(_options, _logger, TryEnqueue, ReportIgnoredEvent);
        _platformViews = new CaptureLifecycle(_platformHandler, _logger);
        _platformHandler.ConfigureHandler(HandleKeyPress);
        if (_options.EnableDiagnostics)
            _platformHandler.ConfigureDiagnostics(_diagnostics.Report);
    }

    /// <inheritdoc/>
    public void Initialize(object platformView)
    {
        ArgumentNullException.ThrowIfNull(platformView);
        lock (_lockObject)
        {
            ThrowIfDisposed();
            _platformViews.Attach(platformView, true);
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
            _health.Input();
            generation = _generation;
            currentHandlers = _options.EnableDiagnostics || metricsEnabled
                ? _registry.Snapshot : _registry.Select(key.Device?.Id);
            routingScopes = _router.Snapshot;
            key.InputLifetime = _platformViews.Lifetime(key.WindowId);
            if (key.InputLifetime.IsCancellationRequested) return;
        }

        if (isSuspended)
        {
            if (metricsEnabled)
                KeyboardMetricsRecorder.RecordEventIgnored();
            if (_options.EnableDiagnostics)
            {
                _diagnostics.Report(KeyboardDiagnosticEventArgs.FromKeyEvent(
                    key,
                    KeyboardDiagnosticStage.Ignored,
                    "Capture is suspended."));
            }
            return;
        }

        if (_options.ExcludesFocus(key))
        {
            if (metricsEnabled) KeyboardMetricsRecorder.RecordEventIgnored();
            if (_options.FocusInterruption == FocusInterruptionPolicy.ResetPartialInput)
                _interruptions.Exclude(currentHandlers, key);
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
            _diagnostics.Report(KeyboardDiagnosticEventArgs.FromKeyEvent(key));

        if (metricsEnabled)
            KeyboardMetricsRecorder.RecordEventDispatched();

        _pipeline.Dispatch(currentHandlers, key, generation, ref _generation, KeyboardRoutingPlan.Select(routingScopes, key));
    }

    private bool TryEnqueue(HandlerRegistration registration, KeyEventArgs key, long generation)
    {
        lock (_lockObject)
        {
            if (_isDisposed || generation != _generation || _activeSuspensions.Count != 0 ||
                !registration.Active || registration.Scope is { IsEnabled: false }) return false;
            if (registration.Queue?.TryEnqueue(key) == true) return true;
            _health.Dropped();
            return false;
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

            return _registrations.Add(handler, priority, scope, deviceFilter);
        }
    }

    internal IDisposable RegisterBatch(CaptureScope scope, KeyboardRegistrationBatch batch)
    {
        lock (_lockObject)
        {
            ThrowIfDisposed();
            return _registrations.AddBatch(scope, batch);
        }
    }

    internal void RemoveBatch(HandlerRegistration[] registrations)
    {
        HandlerRegistration[] active;
        lock (_lockObject)
        {
            active = Array.FindAll(registrations, static entry => entry.Active);
            _registrations.TrackRemoval(active);
        }
        foreach (var registration in active) _registrations.Retire(registration);
    }

    private void ReportIgnoredEvent(KeyEventArgs key, string reason)
    {
        if (_options.EnableDiagnostics)
        {
            _diagnostics.Report(KeyboardDiagnosticEventArgs.FromKeyEvent(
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

            return new PlatformViewLease(this, platformView, _platformViews.Attach(platformView, false));
        }
    }

    /// <inheritdoc/>
    public bool DetachPlatformView(object platformView)
    {
        lock (_lockObject)
            return platformView is not null && !_isDisposed && _platformViews.Detach(platformView);
    }

    internal void ReleasePlatformView(object platformView, long registrationId)
    {
        lock (_lockObject)
            if (!_isDisposed) _platformViews.Release(platformView, registrationId);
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
            _registrations.TrackRemoval(removed);
        }
        foreach (var registration in removed) _registrations.Retire(registration);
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
        foreach (var registration in registrations) _interruptions.Reset(registration, InputResetReason.Suspension);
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
            if (removed is not null) _registrations.TrackRemoval([removed]);
        }
        if (removed is not null) _registrations.Retire(removed);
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
            _router.Add(child);
        }
    }

    internal void RefreshRoutes()
    {
        Func<KeyEventArgs, bool>? changed;
        HandlerRegistration[] registrations;
        lock (_lockObject)
        {
            changed = _router.Refresh();
            if (changed is null || _options.ScopeInterruption == ScopeInterruptionPolicy.Preserve) return;
            registrations = _registry.Snapshot;
        }
        foreach (var registration in registrations)
            _interruptions.Reset(registration, InputResetReason.RouteChanged, changed);
    }

    internal void ResetScope(CaptureScope scope)
    {
        HandlerRegistration[] registrations;
        lock (_lockObject) registrations = _registry.Snapshot.Where(item => item.Scope?.IsWithin(scope) == true).ToArray();
        foreach (var registration in registrations) _interruptions.Reset(registration, InputResetReason.ScopeDisabled);
    }

    internal void RemoveScope(CaptureScope scope)
    {
        HandlerRegistration[] registrations;
        lock (_lockObject)
        {
            _router.Remove(scope);
            registrations = _registry.Snapshot.Where(item => ReferenceEquals(item.Scope, scope)).ToArray();
            _registrations.TrackRemoval(registrations);
        }
        RefreshRoutes();
        foreach (var registration in registrations) _registrations.Retire(registration);
    }

    internal void ResumeCapture(long suspensionId)
    {
        lock (_lockObject)
        {
            if (_isDisposed) return;
            _activeSuspensions.Remove(suspensionId);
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
            _router.Clear();
            shouldDispose = disposing;
            registrations = _registry.Snapshot;
            Interlocked.Increment(ref _generation);
            _registrations.TrackRemoval(registrations);
            _activeSuspensions.Clear();
            _platformViews.Clear();
        }

        if (!shouldDispose)
            return;

        if (_devices is not null) _devices.DeviceDisconnected -= OnDisconnected;
        foreach (var registration in registrations) _registrations.Retire(registration);
        lock (_lockObject) _shutdown = _workers.DrainAsync();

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
