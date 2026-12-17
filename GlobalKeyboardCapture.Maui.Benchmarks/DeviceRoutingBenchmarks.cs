using BenchmarkDotNet.Attributes;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Benchmarks;

[MemoryDiagnoser]
public class DeviceRoutingBenchmarks
{
    private readonly HandlerRegistry _registry = new();
    private readonly KeyboardEventPipeline _pipeline = new(new KeyHandlerOptions().Snapshot(),
        NullLogger<KeyHandlerService>.Instance, static (_, _, _) => false, static (_, _) => { });
    private readonly KeyEventArgs _event = new() { Character = 'A', Device = new(1) };
    private long _generation;

    [Params(10, 100, 1000)]
    public int Registrations { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        for (var i = 0; i < Registrations; i++)
            _registry.GetOrAdd(new BenchmarkNoOpHandler(), i % 3, null,
                i % 10 == 0 ? null : new KeyboardDeviceFilter(i % 8), out _);
    }

    [Benchmark(Baseline = true)]
    public void Linear() => _pipeline.Dispatch(_registry.Snapshot, _event, 0, ref _generation, default);

    [Benchmark]
    public void Indexed() => _pipeline.Dispatch(_registry.Select(_event.Device?.Id), _event, 0, ref _generation, default);
}
