using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using Microsoft.Extensions.Logging;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class RegistrationCoordinator(KeyHandlerService owner, HandlerRegistry _registry, CaptureHealth _health,
    CaptureSettings _options, ILogger<KeyHandlerService> _logger, AsyncHandlerCoordinator _workers,
    InputInterruptionCoordinator _interruptions, Func<HandlerRegistration, IAsyncKeyHandler, KeyEventArgs, CancellationToken, Task> execute)
{
    internal IDisposable Add(IKeyHandler handler, int priority, CaptureScope? scope, KeyboardDeviceFilter? deviceFilter)
    {
        var registration = _registry.GetOrAdd(handler, priority, scope, deviceFilter, out var added);
        if (!added) return HandlerRegistrationToken.Unowned;
        ConfigureQueue(registration);
        return new HandlerRegistrationToken(owner, registration.Id);
    }

    internal IDisposable AddBatch(CaptureScope scope, KeyboardRegistrationBatch batch)
    {
        var added = new List<HandlerRegistration>(batch.Items.Count);
        foreach (var item in batch.Items)
        {
            var entry = _registry.GetOrAdd(item.Handler, item.Priority, scope, item.Filter, out var created, publish: false);
            if (!created) continue;
            ConfigureQueue(entry);
            added.Add(entry);
        }
        if (added.Count > 0) _registry.Publish();
        return new BatchRegistrationToken(owner, added.ToArray());
    }

    private void ConfigureQueue(HandlerRegistration registration)
    {
        _health.Track(registration, 1);
        if (registration.Handler is IAsyncKeyHandler asyncHandler)
            registration.Queue = new AsyncKeyboardQueue(_options.AsyncQueueCapacity,
                (snapshot, token) => execute(registration, asyncHandler, snapshot, token),
                exception => _logger.LogError(exception, "Asynchronous queue failed"));
    }

    // Called under the registry lock. Publish worker ownership before cancellation can run user code.
    internal void TrackRemoval(HandlerRegistration[] removed)
    {
        if (removed.Length == 0) return;
        foreach (var registration in removed)
        {
            _health.Track(registration, -1);
            registration.Active = false;
            if (registration.Queue is { } queue) _workers.Track(queue);
        }
        _registry.RemoveInactive();
    }

    internal void Retire(HandlerRegistration registration)
    {
        _interruptions.Reset(registration, InputResetReason.Removal);
        if (registration.Queue is { } queue) _workers.Stop(queue);
    }

}
