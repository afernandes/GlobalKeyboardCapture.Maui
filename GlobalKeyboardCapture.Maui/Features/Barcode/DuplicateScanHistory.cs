using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

// Only opt-in profiles keep the most recent decoded value. Never emit it in telemetry.
internal sealed class DuplicateScanHistory(TimeProvider clock, DuplicateScanPolicy policy, TimeSpan window)
{
    private readonly Dictionary<string, (string Value, long Time)> _last = new(StringComparer.Ordinal);

    internal bool Recent(long now)
    {
        foreach (var item in _last.Values)
            if (clock.GetElapsedTime(item.Time, now) < window) return true;
        return false;
    }

    internal void Emit(BarcodeScanResult scan, long timestamp, ref ScanBatch batch, bool consume)
    {
        var found = _last.TryGetValue(scan.ProfileName, out var previous);
        _last[scan.ProfileName] = (scan.Value, timestamp);
        var elapsed = clock.GetElapsedTime(previous.Time, timestamp);
        if (!found || previous.Value != scan.Value || elapsed < TimeSpan.Zero || elapsed >= window)
        {
            batch.Add(scan, consume);
            return;
        }
        if (consume) batch.Reserve();
        if (policy == DuplicateScanPolicy.Report) batch.Add(scan with { IsDuplicate = true }, consume);
        else if (policy == DuplicateScanPolicy.Reject)
            batch.Add(new ScanRejection(scan.ProfileName, ScanRejectionReason.Duplicate, scan.WindowId));
    }
}
