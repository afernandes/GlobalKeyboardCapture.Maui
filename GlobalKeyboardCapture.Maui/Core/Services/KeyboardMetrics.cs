using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace GlobalKeyboardCapture.Maui.Core.Services;

/// <summary>
/// Publishes the stable meter and instrument names used by opt-in keyboard metrics.
/// Enable collection with <see cref="Configuration.KeyHandlerOptions.EnableMetrics"/>.
/// </summary>
public static class KeyboardMetrics
{
    /// <summary>Histogram for actual scheduled consumer callback duration.</summary>
    public const string ActionDurationInstrument = "keyboard.actions.duration";
    /// <summary>Counter for failed consumer callbacks.</summary>
    public const string ActionErrorsInstrument = "keyboard.actions.errors";
    /// <summary>The <see cref="Meter"/> name exposed to metric listeners.</summary>
    public const string MeterName = "GlobalKeyboardCapture.Maui";

    /// <summary>Counter for normalized events entering the service.</summary>
    public const string EventsReceivedInstrument = "keyboard.events.received";

    /// <summary>Counter for events admitted to handler dispatch.</summary>
    public const string EventsDispatchedInstrument = "keyboard.events.dispatched";

    /// <summary>Counter for events rejected by pipeline policy.</summary>
    public const string EventsIgnoredInstrument = "keyboard.events.ignored";

    /// <summary>Counter for native auto-repeat events entering the service.</summary>
    public const string EventsRepeatedInstrument = "keyboard.events.repeated";

    /// <summary>Counter for handler invocations accepted by <c>ShouldHandle</c>.</summary>
    public const string HandlerInvocationsInstrument = "keyboard.handlers.invocations";

    /// <summary>Histogram of completed handler invocation durations in nanoseconds.</summary>
    public const string HandlerDurationInstrument = "keyboard.handlers.duration";

    /// <summary>Counter for handler or predicate failures isolated by the service.</summary>
    public const string HandlerErrorsInstrument = "keyboard.handlers.errors";
}
