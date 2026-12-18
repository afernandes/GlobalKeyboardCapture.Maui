using BenchmarkDotNet.Attributes;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.Benchmarks;

[MemoryDiagnoser]
public class Capture250Benchmarks
{
    private BarcodeHandler _scanner = null!;
    private KeySequenceHandler _sequences = null!;
    private readonly KeyEventArgs _input = new() { Text = "AB!XCD!XY" };
    private readonly KeyEventArgs _first = new() { Key = KeyboardKey.F1, Device = new(1) };
    private readonly KeyEventArgs _second = new() { Key = KeyboardKey.F2, Device = new(1) };

    [GlobalSetup]
    public void Setup()
    {
        var options = new KeyHandlerOptions { ScannerMatchPolicy = ScannerMatchPolicy.LongestMatch };
        foreach (var delimiter in new[] { "!", "!XY" })
            options.BarcodeProfiles.Add(new BarcodeScannerProfile(delimiter) { MinLength = 2, EndDelimiter = delimiter });
        _scanner = new BarcodeHandler(options);
        _sequences = new KeySequenceHandler { Isolation = SequenceIsolationMode.PerSource };
        _sequences.RegisterSequence([KeyGesture.Parse("F1"), KeyGesture.Parse("F2")], static () => { });
    }

    [Benchmark]
    public void OverlappingFrames() => _scanner.HandleKey(_input);

    [Benchmark]
    public void IsolatedSequence()
    {
        _sequences.HandleKey(_first);
        _sequences.HandleKey(_second);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _scanner.Dispose();
        _sequences.Dispose();
    }
}
