using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal static class KeyboardMetricsRecorder
{
    private static readonly Meter Meter = new(KeyboardMetrics.MeterName);
    private static readonly Histogram<long> ActionDuration = Meter.CreateHistogram<long>(KeyboardMetrics.ActionDurationInstrument, "ns");
    private static readonly Counter<long> ActionErrors = Meter.CreateCounter<long>(KeyboardMetrics.ActionErrorsInstrument, "{error}");

    public static void RecordActionDuration(long started) => ActionDuration.Record((long)Stopwatch.GetElapsedTime(started).TotalNanoseconds);
    public static void RecordActionError() => ActionErrors.Add(1);
    private static readonly Counter<long> EventsReceived =
        Meter.CreateCounter<long>(KeyboardMetrics.EventsReceivedInstrument, "{event}");
    private static readonly Counter<long> EventsDispatched =
        Meter.CreateCounter<long>(KeyboardMetrics.EventsDispatchedInstrument, "{event}");
    private static readonly Counter<long> EventsIgnored =
        Meter.CreateCounter<long>(KeyboardMetrics.EventsIgnoredInstrument, "{event}");
    private static readonly Counter<long> EventsRepeated =
        Meter.CreateCounter<long>(KeyboardMetrics.EventsRepeatedInstrument, "{event}");
    private static readonly Counter<long> HandlerInvocations =
        Meter.CreateCounter<long>(KeyboardMetrics.HandlerInvocationsInstrument, "{invocation}");
    private static readonly Histogram<long> HandlerDuration =
        Meter.CreateHistogram<long>(KeyboardMetrics.HandlerDurationInstrument, "ns");
    private static readonly Counter<long> HandlerErrors =
        Meter.CreateCounter<long>(KeyboardMetrics.HandlerErrorsInstrument, "{error}");

    public static void RecordEventReceived(bool isRepeat)
    {
        EventsReceived.Add(1);
        if (isRepeat)
            EventsRepeated.Add(1);
    }

    public static void RecordEventDispatched() => EventsDispatched.Add(1);

    public static void RecordEventIgnored() => EventsIgnored.Add(1);

    public static void RecordHandlerInvocation() => HandlerInvocations.Add(1);

    public static void RecordHandlerDuration(long startedTimestamp)
    {
        var elapsed = Stopwatch.GetElapsedTime(startedTimestamp);
        HandlerDuration.Record((long)elapsed.TotalNanoseconds);
    }

    public static void RecordHandlerError() => HandlerErrors.Add(1);
}
