using BenchmarkDotNet.Attributes;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Benchmarks;

[MemoryDiagnoser]
public class ProfileSelectionBenchmarks
{
    private readonly KeyEventArgs _input = new() { Text = "12345!", Device = new(1) };
    private BarcodeHandler _scanner = null!;

    [Params(1, 5, 20, 100)]
    public int Profiles { get; set; }

    [Params(false, true)]
    public bool Overlap { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var options = new KeyHandlerOptions();
        for (int i = 1; i <= Profiles; i++)
        {
            options.BarcodeProfiles.Add(new BarcodeScannerProfile($"scanner-{i}")
            {
                DeviceId = Overlap ? 1 : i,
                EndDelimiter = "!",
                MinLength = 3
            });
        }
        _scanner = new BarcodeHandler(options);
    }

    [Benchmark]
    public void Match()
    {
        _input.Handled = false;
        _scanner.HandleKey(_input);
    }

    [GlobalCleanup]
    public void Cleanup() => _scanner.Dispose();
}
