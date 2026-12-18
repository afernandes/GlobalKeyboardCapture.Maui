using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Interfaces;

namespace GlobalKeyboardCapture.Maui.Sample;

public partial class MainPage : ContentPage
{
    private readonly DashboardViewModel _dashboard;
#if WINDOWS
    private readonly IKeyHandlerService _keyboard;
    private readonly IGlobalHotkeyService _global;
#endif

    public MainPage(DashboardViewModel dashboard, IKeyHandlerService keyboard, IGlobalHotkeyService globalHotkeys)
    {
        InitializeComponent();
        BindingContext = _dashboard = dashboard;
#if WINDOWS
        _keyboard = keyboard;
        _global = globalHotkeys;
#endif
    }

    public System.Windows.Input.ICommand ClearLogCommand => _dashboard.ClearLogCommand;

    protected override void OnAppearing()
    {
        base.OnAppearing();
#if WINDOWS || ANDROID
        _dashboard.Setup.Filter = () => KeyboardPageScope.ForWindow(Window);
#else
        _dashboard.Setup.Filter = () => null;
#endif
        _dashboard.Start();
#if WINDOWS
        WindowsRuntimeIntegration.TryStart(this, _keyboard, _global);
#endif
    }

    protected override void OnDisappearing()
    {
        _dashboard.Stop();
        base.OnDisappearing();
    }

    private void OnCaptureEntryFocused(object? sender, FocusEventArgs e) => _dashboard.Suspend();
    private void OnCaptureEntryUnfocused(object? sender, FocusEventArgs e) => _dashboard.Resume();
    private void OnTestShortcut(object? sender, EventArgs args)
    {
        ProbeInput.Unfocus();
        _dashboard.TestShortcut();
    }
}
