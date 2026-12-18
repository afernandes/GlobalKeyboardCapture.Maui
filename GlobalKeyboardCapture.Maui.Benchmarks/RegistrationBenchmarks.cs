using BenchmarkDotNet.Attributes;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Benchmarks;

[MemoryDiagnoser]
public class RegistrationBenchmarks
{
    private readonly BenchmarkNoOpHandler[] _handlers = Enumerable.Range(0, 10).Select(_ => new BenchmarkNoOpHandler()).ToArray();
    private readonly IDisposable[] _leases = new IDisposable[10];
    private KeyHandlerService _service = null!;
    private IKeyboardCaptureScope _scope = null!;

    [Params(100, 1000)]
    public int Count { get; set; }

    [Params(false, true)]
    public bool Indexed { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _service = new KeyHandlerService(new BenchmarkPlatformKeyHandler(), NullLogger<KeyHandlerService>.Instance);
        _scope = _service.CreateScope();
        _scope.RegisterHandlers(batch =>
        {
            for (var i = 0; i < Count; i++)
                batch.Add(new BenchmarkNoOpHandler(), filter: Indexed ? new KeyboardDeviceFilter(i % 8) : null);
        });
    }

    [Benchmark(Baseline = true)]
    public void Individual()
    {
        for (var i = 0; i < _handlers.Length; i++)
            _leases[i] = _scope.RegisterHandler(_handlers[i]);
        foreach (var lease in _leases) lease.Dispose();
    }

    [Benchmark]
    public void Batch()
    {
        using var lease = _scope.RegisterHandlers(batch =>
        {
            foreach (var handler in _handlers) batch.Add(handler);
        });
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _scope.Dispose();
        _service.Dispose();
    }
}
