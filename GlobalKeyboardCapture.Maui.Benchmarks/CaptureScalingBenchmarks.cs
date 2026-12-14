using BenchmarkDotNet.Attributes;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Benchmarks;

[MemoryDiagnoser]
public class CaptureScalingBenchmarks
{
    private readonly BenchmarkPlatformKeyHandler _platform = new();
    private readonly KeyEventArgs _key = new() { Character = 'A', Device = new(1, descriptor: "scanner") };
    private KeyHandlerService _service = null!;

    [Params(1, 10, 100, 1000)]
    public int Registrations { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _service = new KeyHandlerService(_platform, NullLogger<KeyHandlerService>.Instance);
        for (var i = 0; i < Registrations; i++)
        {
            _service.RegisterHandler(new BenchmarkNoOpHandler(), new KeyboardDeviceFilter(descriptor: "SCANNER"));
        }
    }

    [Benchmark]
    public void DispatchFiltered() => _platform.Dispatch(_key);

    [GlobalCleanup]
    public void Cleanup() => _service.Dispose();
}
