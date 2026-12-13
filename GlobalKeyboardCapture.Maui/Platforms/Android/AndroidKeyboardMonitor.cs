using Android.Hardware.Input;
using Android.Views;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui;

internal sealed class AndroidKeyboardMonitor : Java.Lang.Object, InputManager.IInputDeviceListener
{
    private InputManager? _manager;
    private readonly KeyboardDeviceRegistry _registry = new();

    public AndroidKeyboardMonitor()
    {
        _manager = Android.App.Application.Context.GetSystemService(Android.Content.Context.InputService) as InputManager;
        if (_manager is null) return;
        using var handler = new Android.OS.Handler(Android.OS.Looper.MainLooper!);
        _manager.RegisterInputDeviceListener(this, handler);
        _registry.IsSupported = true;
        foreach (var id in _manager.GetInputDeviceIds() ?? []) Refresh(id);
    }

    public KeyboardDeviceRegistry Registry => _registry;

    public void OnInputDeviceAdded(int deviceId) => Refresh(deviceId);
    public void OnInputDeviceChanged(int deviceId) => Refresh(deviceId);
    public void OnInputDeviceRemoved(int deviceId) => _registry.Remove(deviceId);

    private void Refresh(int id)
    {
        var device = _manager?.GetInputDevice(id);
        if (device is null || !device.SupportsSource(InputSourceType.Keyboard))
        {
            _registry.Remove(id);
            return;
        }
        _registry.Update(Describe(id, device));
    }

    internal static KeyboardDeviceInfo Describe(int id, InputDevice? device) =>
        new(id, device?.Name, device?.IsVirtual ?? false,
            OperatingSystem.IsAndroidVersionAtLeast(29) && device?.IsExternal == true, device?.Descriptor);

    protected override void Dispose(bool disposing)
    {
        if (disposing && Interlocked.Exchange(ref _manager, null) is { } manager)
        {
            manager.UnregisterInputDeviceListener(this);
            _registry.IsSupported = false;
        }
        base.Dispose(disposing);
    }
}
