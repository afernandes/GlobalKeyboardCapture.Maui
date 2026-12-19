using BenchmarkDotNet.Attributes;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Benchmarks;

[MemoryDiagnoser]
public class SequenceScalingBenchmarks
{
    private KeyHandlerService _service = null!;
    private KeySequenceHandler _handler = null!;
    private KeyEventArgs[] _sources = [];
    private KeyEventArgs[] _matching = [];
    private readonly KeyboardConflictQuery _page = new() { MaxResults = 20, IncludeSharedPrefixes = true };

    [Params(1, 8, 64)]
    public int Sources { get; set; }

    [Params(100, 500, 1000)]
    public int Bindings { get; set; }

    [Params(false, true)]
    public bool Shared { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _service = new KeyHandlerService(new BenchmarkPlatformKeyHandler(), NullLogger<KeyHandlerService>.Instance);
        _handler = new KeySequenceHandler { Isolation = SequenceIsolationMode.PerSource };
        for (var i = 0; i < Bindings; i++)
        {
            var key = new KeyGesture((char)(0x4e00 + i));
            _handler.RegisterSequence([Shared ? KeyGesture.Parse("F1") : key, key], static () => { });
        }
        _service.RegisterHandler(_handler);
        _sources = Enumerable.Range(1, Sources).Select(id =>
            new KeyEventArgs { Device = new(id), Key = KeyboardKey.F4 }).ToArray();
        _matching = Enumerable.Range(1, Sources).Select(id => Shared
            ? new KeyEventArgs { Device = new(id), Key = KeyboardKey.F1 }
            : new KeyEventArgs { Device = new(id), Character = (char)0x4e00 }).ToArray();
        _service.FindConflicts(_page);
    }

    [Benchmark]
    public void OpenSources()
    {
        _handler.ResetInput();
        foreach (var source in _sources) _handler.HandleKey(source);
    }

    [Benchmark]
    public void MatchingSources()
    {
        _handler.ResetInput();
        foreach (var source in _matching) _handler.HandleKey(source);
    }

    [Benchmark]
    public long WarmPage() => _service.FindConflicts(_page).TotalCount;

    [Benchmark]
    public long ChangedCatalog()
    {
        using var temporary = _handler.RegisterSequence(["F1", "F3"], static () => { });
        return WarmPage();
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _service.Dispose();
        _handler.Dispose();
    }
}
