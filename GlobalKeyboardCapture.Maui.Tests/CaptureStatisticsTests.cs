using System.Diagnostics;
using System.Text.Json;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Sample.Diagnostics;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class CaptureStatisticsTests
{
    [Fact]
    public void Export_SensitiveScan_ContainsOnlyAggregateNumbers()
    {
        var stats = new CaptureStatistics();
        stats.ObserveDispatch(Stopwatch.GetTimestamp());
        stats.ObserveScan(new BarcodeScanResult
        {
            Value = "sensitive",
            RawValue = "private",
            ProfileName = "secret",
            Device = new(123)
        });
        stats.Reject();

        using var json = JsonDocument.Parse(stats.Export());
        var properties = json.RootElement.EnumerateObject().ToArray();
        properties.Should().HaveCount(5);
        properties.Should().OnlyContain(property => property.Value.ValueKind == JsonValueKind.Number);
        foreach (var name in new[] { "events", "acceptedScans", "rejectedScans" })
            json.RootElement.GetProperty(name).GetInt32().Should().Be(1);
    }
}
