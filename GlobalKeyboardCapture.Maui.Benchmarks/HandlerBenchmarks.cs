using BenchmarkDotNet.Attributes;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.Benchmarks;

[MemoryDiagnoser]
public class HandlerBenchmarks
{
    private readonly HotkeyHandler _hotkeyHandler = new();
    private readonly BarcodeHandler _barcodeHandler = new(new KeyHandlerOptions());
    private readonly KeyEventArgs _hotkey = new()
    {
        Character = 'K',
        ControlKey = true
    };
    private readonly KeyEventArgs _scannerCharacter = new() { Character = '1' };
    private readonly KeyEventArgs _terminator = new() { Key = KeyboardKey.Enter };

    public HandlerBenchmarks()
    {
        _hotkeyHandler.RegisterHotkey("Ctrl+K", static () => { });
    }

    [Benchmark]
    public void HotkeyLookup() => _hotkeyHandler.HandleKey(_hotkey);

    [Benchmark]
    public void HotkeyMiss() => _hotkeyHandler.HandleKey(_scannerCharacter);

    [Benchmark]
    public void ScannerBuffering()
    {
        _barcodeHandler.ResetInput();
        for (var index = 0; index < 12; index++) _barcodeHandler.HandleKey(_scannerCharacter);
    }

    [Benchmark]
    public void ScannerCompleteRead()
    {
        ScannerBuffering();
        _barcodeHandler.HandleKey(_terminator);
    }

    [Benchmark]
    public void ScannerOverflow()
    {
        _barcodeHandler.ResetInput();
        for (var index = 0; index < 4097; index++) _barcodeHandler.HandleKey(_scannerCharacter);
        _barcodeHandler.HandleKey(_terminator);
    }
}
