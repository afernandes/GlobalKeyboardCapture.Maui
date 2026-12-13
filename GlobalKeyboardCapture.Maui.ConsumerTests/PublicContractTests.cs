using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.ConsumerTests;

public sealed class PublicContractTests
{
    [Fact]
    public void RegisterHotkey_ActualAssembly_ExecutesLocationBinding()
    {
        Assert.NotEqual(typeof(PublicContractTests).Assembly, typeof(HotkeyHandler).Assembly);
        var handler = new HotkeyHandler { Execution = new KeyboardActionDispatcher(new ImmediateDispatcher()) };
        var calls = 0;
        using var token = handler.RegisterHotkey(new KeyBinding(KeyGesture.Parse("Ctrl+Enter"), KeyLocation.Numpad), () => calls++);
        handler.HandleKey(new KeyEventArgs { Key = KeyboardKey.Enter, ControlKey = true, Location = KeyLocation.Numpad });
        Assert.Equal(1, calls);
    }

    [Fact]
    public void HandleKey_ActualAssembly_PreservesScannerText()
    {
        using var handler = new BarcodeHandler(new KeyHandlerOptions { MinBarcodeLength = 2 });
        string? value = null;
        handler.BarcodeScanned += (_, scan) => value = scan;
        handler.HandleKey(new KeyEventArgs { Character = 'A', Text = "á🙂", ShiftKey = true });
        handler.HandleKey(new KeyEventArgs { Key = KeyboardKey.Enter });
        Assert.Equal("á🙂", value);
    }
}
