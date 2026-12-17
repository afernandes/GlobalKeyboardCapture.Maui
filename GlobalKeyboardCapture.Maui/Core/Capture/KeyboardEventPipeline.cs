using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using Microsoft.Extensions.Logging;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class KeyboardEventPipeline(
    CaptureSettings options,
    ILogger<KeyHandlerService> logger,
    Func<HandlerRegistration, KeyEventArgs, long, bool> tryEnqueue,
    Action<KeyEventArgs, string> reportIgnored)
{
    internal static void Interrupt(HandlerRegistration[] registrations, KeyEventArgs key)
    {
        foreach (var registration in registrations)
        {
            if (!registration.Active || registration.Scope is { IsEnabled: false }
                || registration.Scope?.Matches(key) == false
                || registration.DeviceFilter?.Matches(key) == false) continue;
            if (registration.Handler is Handlers.BarcodeHandler scanner) scanner.Interrupt(key);
            if (registration.Handler is Handlers.KeySequenceHandler sequences) sequences.Interrupt(key);
        }
    }

    internal void Dispatch(HandlerRegistration[] currentHandlers, KeyEventArgs key, long generation,
        ref long currentGeneration, ScopeRoute route)
    {
        var level = route.Bubble;
        while (true)
        {
            DispatchLevel(currentHandlers, key, generation, ref currentGeneration, route, level);
            if (level is null || level == route.Exclusive || key.Handled || !level.IsEnabled) return;
            level = level.Parent;
        }
    }

    private void DispatchLevel(HandlerRegistration[] currentHandlers, KeyEventArgs key, long generation,
        ref long currentGeneration, ScopeRoute route, CaptureScope? level)
    {
        var origin = KeyboardInputOrigin.From(key);
        var metricsEnabled = options.EnableMetrics;
        var stopOnHandled = options.StopOnHandled;
        foreach (var registration in currentHandlers)
        {
            if (key.InputLifetime.IsCancellationRequested || generation != Volatile.Read(ref currentGeneration)) break;
            if (!registration.Active || !route.Allows(registration.Scope, level)) continue;
            if (registration.Scope is { IsEnabled: false })
            {
                reportIgnored(key, "Handler scope is disabled.");
                continue;
            }
            if (registration.Scope?.Matches(key) == false)
            {
                reportIgnored(key, "Origin does not match the scope device filter.");
                continue;
            }
            if (registration.DeviceFilter is { } deviceFilter && !deviceFilter.Matches(key))
            {
                reportIgnored(key, "Origin does not match the handler device filter.");
                continue;
            }

            var handler = registration.Handler;
            var measureDuration = false;
            var startedTimestamp = 0L;
            try
            {
                var selected = handler.ShouldHandle(key);
                origin.Restore(key);
                if (selected && !key.InputLifetime.IsCancellationRequested && registration.Active && generation == Volatile.Read(ref currentGeneration)
                    && registration.Scope is not { IsEnabled: false })
                {
                    if (metricsEnabled)
                        KeyboardMetricsRecorder.RecordHandlerInvocation();
                    if (handler is IAsyncKeyHandler)
                    {
                        var accepted = tryEnqueue(registration, key, generation);
                        if (!accepted)
                        {
                            if (metricsEnabled) KeyboardMetricsRecorder.RecordEventIgnored();
                            reportIgnored(key, "Asynchronous queue is full or registration ended.");
                        }
                    }
                    else
                    {
                        if (metricsEnabled)
                        {
                            startedTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
                            measureDuration = true;
                        }
                        handler.HandleKey(key);
                    }
                }
            }
            catch (Exception ex)
            {
                if (metricsEnabled)
                    KeyboardMetricsRecorder.RecordHandlerError();
                logger.LogError(ex, "Handler failed to process key event");
            }
            finally
            {
                origin.Restore(key);
                if (measureDuration)
                    KeyboardMetricsRecorder.RecordHandlerDuration(startedTimestamp);
            }

            if (stopOnHandled && key.Handled)
            {
                reportIgnored(key, "Remaining handlers skipped because StopOnHandled is enabled.");
                break;
            }
        }
    }
}
