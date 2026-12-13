using System.Diagnostics.Metrics;
using BenchmarkDotNet.Attributes;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Benchmarks;

[MemoryDiagnoser]
public class ObservedMetricsBenchmarks
{
    private readonly BenchmarkPlatformKeyHandler _platform = new();
    private readonly KeyEventArgs _key = new() { Character = 'A' };
    private MeterListener _listener = null!;
    private KeyHandlerService _service = null!;
    private long _measurements;

    [GlobalSetup]
    public void Setup()
    {
        _listener = new MeterListener();
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == KeyboardMetrics.MeterName) listener.EnableMeasurementEvents(instrument);
        };
        _listener.SetMeasurementEventCallback<long>((_, value, _, _) => Interlocked.Add(ref _measurements, value));
        _listener.Start();
        _service = new KeyHandlerService(_platform, NullLogger<KeyHandlerService>.Instance,
            new KeyHandlerOptions { EnableMetrics = true });
        _service.RegisterHandler(new BenchmarkNoOpHandler());
    }

    [Benchmark]
    public void MetricsWithListener() => _platform.Dispatch(_key);

    [GlobalCleanup]
    public void Cleanup()
    {
        _service.Dispose();
        _listener.Dispose();
    }
}
