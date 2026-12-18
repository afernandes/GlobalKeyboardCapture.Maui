namespace GlobalKeyboardCapture.Maui.Handlers;

internal static class ScannerTimingPolicy
{
    internal static TimeSpan Average(TimeSpan duration, int length) =>
        length > 1 ? TimeSpan.FromTicks(duration.Ticks / (length - 1)) : TimeSpan.Zero;
    internal static bool TooSlow(TimeSpan average, TimeSpan? limit) => limit.HasValue && average > limit.Value;
    internal static bool Expired(TimeSpan gap, TimeSpan limit) => gap >= limit;
}
