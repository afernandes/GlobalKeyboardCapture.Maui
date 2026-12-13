using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;

public sealed class CheckoutPage : ContentPage
{
    private readonly IKeyHandlerService _keyboard;
    private readonly BarcodeHandler _barcode;
    private readonly HotkeyHandler _hotkeys;
    private IKeyboardCaptureScope? _scope;
    private readonly Label _status = new() { Text = "Ready" };
    private IDisposable? _editRegistration;

    public CheckoutPage(
        IKeyHandlerService keyboard,
        KeyboardHandlerFactory factory)
    {
        _keyboard = keyboard;
        _barcode = factory.CreateBarcodeHandler();
        _hotkeys = factory.CreateHotkeyHandler();
        Content = _status;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_scope is not null)
            return;
        _barcode.ScanCompleted += OnScanCompleted;
        _editRegistration = _hotkeys.RegisterHotkey("F2", () => _status.Text = "Edit mode");
        _scope = _keyboard.CreateScope("Checkout");
        _scope.RegisterHandler(_barcode, priority: 100);
        _scope.RegisterHandler(_hotkeys, priority: 50);
    }

    protected override void OnDisappearing()
    {
        _scope?.Dispose();
        _scope = null;
        _barcode.ScanCompleted -= OnScanCompleted;
        _editRegistration?.Dispose();
        _editRegistration = null;
        _barcode.ResetInput();
        base.OnDisappearing();
    }

    private void OnScanCompleted(object? sender, BarcodeScanResult scan) =>
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_scope is not null)
                _status.Text = $"Scan received ({scan.CharacterCount} UTF-16 units)";
        });
}
