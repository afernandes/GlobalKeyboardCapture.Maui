using BenchmarkDotNet.Attributes;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.Benchmarks;

[MemoryDiagnoser]
public class SequenceBenchmarks
{
    private readonly KeySequenceHandler _handler = new(SequenceOverlapPolicy.PreferLongest);
    private readonly KeyEventArgs[] _keys = "ABCD".Select(c => new KeyEventArgs { Character = c }).ToArray();

    [GlobalSetup]
    public void Setup()
    {
        _handler.RegisterSequence(["A", "B"], static () => { });
        _handler.RegisterSequence(["A", "B", "C"], static () => { });
        _handler.RegisterSequence(["A", "B", "C", "D"], static () => { });
    }

    [Benchmark]
    public void NestedSequence()
    {
        _handler.ResetInput();
        foreach (var key in _keys)
        {
            key.Handled = false;
            _handler.HandleKey(key);
        }
    }

    [GlobalCleanup]
    public void Cleanup() => _handler.Dispose();
}
