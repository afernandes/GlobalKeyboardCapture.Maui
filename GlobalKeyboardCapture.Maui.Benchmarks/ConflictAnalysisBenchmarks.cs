using BenchmarkDotNet.Attributes;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Benchmarks;

[MemoryDiagnoser]
public class ConflictAnalysisBenchmarks
{
    private KeyHandlerService _service = null!;

    [Params(1000, 10000)]
    public int Bindings { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _service = new KeyHandlerService(new BenchmarkPlatformKeyHandler(), NullLogger<KeyHandlerService>.Instance);
        var handler = new HotkeyHandler();
        for (int i = 0; i < Bindings; i++)
            handler.RegisterHotkey(new KeyGesture((char)(0x4e00 + i)), static () => { });
        _service.RegisterHandler(handler);
    }

    [Benchmark]
    public int Analyze() => _service.AnalyzeConflicts().Count;

    [GlobalCleanup]
    public void Cleanup() => _service.Dispose();
}
