using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class KeyboardCatalogQueries(object gate, HandlerRegistry registry, ScopeRouter router,
    CaptureSettings options, CaptureLifecycle views, Func<bool> isCapturing)
{
    /// <summary>Gets a detached snapshot of active bindings exposed by registered providers.</summary>
    internal IReadOnlyList<KeyBinding> GetRegisteredBindings()
    {
        HandlerRegistration[] registrations;
        lock (gate) registrations = registry.Snapshot;
        var bindings = new List<KeyBinding>();
        foreach (var entry in registrations)
            if (entry.Active && entry.Scope is not { IsEnabled: false } && entry.Handler is IKeyBindingProvider provider)
                bindings.AddRange(provider.RegisteredBindings);
        return bindings;
    }

    /// <summary>Reports potential overlaps across active command handlers. Device-filter intersection is not inferred.</summary>
    internal IReadOnlyList<KeyboardBindingConflict> GetBindingConflicts()
    {
        HandlerRegistration[] registrations;
        lock (gate) registrations = registry.Snapshot;
        return KeyboardBindingInspector.Inspect(registrations);
    }

    /// <inheritdoc/>
    internal IReadOnlyList<KeyboardBindingCandidate> FindBindings(KeyBinding binding, KeyboardDeviceFilter? filter = null)
    {
        HandlerRegistration[] registrations;
        lock (gate) registrations = registry.Snapshot;
        return KeyboardBindingIndex.Get(registrations).Find(binding, filter);
    }

    /// <inheritdoc/>
    internal IReadOnlyList<KeyboardRouteDecision> Explain(KeyBinding binding, KeyEventArgs origin)
    {
        ArgumentNullException.ThrowIfNull(origin);
        HandlerRegistration[] entries;
        CaptureScope[] scopes;
        KeyboardRouteReason? excluded;
        lock (gate)
        {
            entries = registry.Snapshot;
            scopes = router.Snapshot;
            excluded = !isCapturing() || views.Lifetime(origin.WindowId).IsCancellationRequested ? KeyboardRouteReason.Inactive :
                options.ExcludesFocus(origin) ? KeyboardRouteReason.FocusExcluded :
                (origin.IsRepeat && !options.AllowKeyRepeat || origin.EventType == KeyboardEventType.KeyUp && !options.CaptureKeyUp)
                    ? KeyboardRouteReason.EventExcluded : null;
        }
        return KeyboardBindingInspector.Explain(entries, KeyboardRoutingPlan.Select(scopes, origin), binding, origin, excluded);
    }

    /// <inheritdoc/>
    internal IReadOnlyList<KeyboardBindingConflict> AnalyzeConflicts(KeyEventArgs? origin = null)
    {
        HandlerRegistration[] registrations;
        CaptureScope[] routes;
        lock (gate)
        {
            registrations = registry.Snapshot;
            routes = router.Snapshot;
        }
        return KeyboardBindingInspector.Inspect(registrations, true, options.StopOnHandled, origin,
            origin is null ? default : KeyboardRoutingPlan.Select(routes, origin));
    }

    internal KeyboardConflictPage FindConflicts(KeyboardConflictQuery query, KeyEventArgs? origin)
    {
        HandlerRegistration[] entries;
        CaptureScope[] scopes;
        lock (gate)
        {
            entries = registry.Snapshot;
            scopes = router.Snapshot;
        }
        return KeyboardBindingInspector.Page(entries, options.StopOnHandled, origin,
            origin is null ? default : KeyboardRoutingPlan.Select(scopes, origin), query);
    }
}
