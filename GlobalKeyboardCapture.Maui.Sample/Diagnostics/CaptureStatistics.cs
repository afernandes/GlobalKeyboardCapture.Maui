using System.Diagnostics;
using System.Text.Json;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Sample.Diagnostics;

internal sealed class CaptureStatistics
{
    private long _events;
    private long _completed;
    private long _rejected;
    private double _totalMilliseconds;
    private double _peakMilliseconds;

    internal string ObserveDispatch(long timestamp)
    {
        var elapsed = Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds;
        _events++;
        _totalMilliseconds += elapsed;
        _peakMilliseconds = Math.Max(_peakMilliseconds, elapsed);
        return $"{_events:N0} events  ·  mean {_totalMilliseconds / _events:F2} ms  ·  peak {_peakMilliseconds:F2} ms";
    }

    internal void Reject() => _rejected++;

    internal string ObserveScan(BarcodeScanResult scan)
    {
        _completed++;
        var interval = scan.CharacterCount > 1
            ? scan.Duration.TotalMilliseconds / (scan.CharacterCount - 1)
            : 0;
        return $"{scan.CharacterCount} chars  ·  {scan.Duration.TotalMilliseconds:F1} ms  ·  {interval:F1} ms between characters";
    }

    internal string Export()
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("events", _events);
            writer.WriteNumber("acceptedScans", _completed);
            writer.WriteNumber("rejectedScans", _rejected);
            writer.WriteNumber("meanDispatchToUiMs", _events == 0 ? 0 : _totalMilliseconds / _events);
            writer.WriteNumber("peakDispatchToUiMs", _peakMilliseconds);
            writer.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
    }
}
