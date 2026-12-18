using System.Collections.ObjectModel;
using System.Diagnostics;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Sample.Diagnostics;

namespace GlobalKeyboardCapture.Maui.Sample;

public partial class MainPage : ContentPage
{
    private const int MAX_DIAGNOSTIC_ENTRIES = 80;

    private readonly IKeyHandlerService _keyHandlerService;
    private readonly IKeyboardDeviceService _devices;
    private readonly IGlobalHotkeyService _globalHotkeyService;
    private readonly KeyDisplayHandler _keyDisplayHandler = new();
    private readonly BarcodeHandler _barcodeHandler;
    private readonly HotkeyHandler _hotkeyHandler;
    private readonly KeySequenceHandler _sequenceHandler;
    private readonly ObservableCollection<string> _diagnostics = [];
    private readonly List<IDisposable> _gestureRegistrations = [];
    private IKeyboardCaptureScope? _pageScope;
    private IDisposable? _captureSuspension;
    private IDisposable? _globalHotkeyRegistration;
    private readonly CaptureStatistics _statistics = new();
    private int _counter;
    private volatile bool _reveal;
    private KeyGesture? _probe;
    private int _visibilityGeneration;

    public System.Windows.Input.ICommand ClearLogCommand { get; }

    private readonly IKeyboardShortcutService _shortcuts;
    private readonly ScannerCalibrationService _calibration;
    private readonly KeyGestureReader _reader;
    private CancellationTokenSource? _operation;

    public MainPage(
        IKeyboardShortcutService shortcuts,
        ScannerCalibrationService calibration,
        KeyGestureReader reader,
        IKeyHandlerService keyHandlerService,
        IGlobalHotkeyService globalHotkeyService,
        IKeyboardDeviceService devices,
        KeyboardHandlerFactory handlerFactory)
    {
        ClearLogCommand = new Command(() => _diagnostics.Clear());
        InitializeComponent();
        BindingContext = this;
#if KEYBOARD_INTEGRATION
        RevealSwitch.IsToggled = true;
#endif

        _shortcuts = shortcuts;
        _calibration = calibration;
        _reader = reader;
        _devices = devices;
        _keyHandlerService = keyHandlerService;
        _globalHotkeyService = globalHotkeyService;
        _barcodeHandler = handlerFactory.CreateBarcodeHandler();
        _hotkeyHandler = handlerFactory.CreateHotkeyHandler();
        _sequenceHandler = handlerFactory.CreateSequenceHandler();
        DiagnosticsList.ItemsSource = _diagnostics;

        PlatformLabel.Text = DeviceInfo.Platform.ToString();
        UpdatePipelineStatus();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_pageScope is not null)
            return;

        _keyDisplayHandler.KeyPressed += OnKeyPressed;
        _barcodeHandler.ScanCompleted += OnScanCompleted;
        _barcodeHandler.ScanRejected += OnScanRejected;
        _devices.DeviceConnected += OnDeviceChanged;
        _devices.DeviceDisconnected += OnDeviceChanged;
        _devices.DeviceChanged += OnDeviceChanged;
        _sequenceHandler.ProgressChanged += OnSequenceProgressChanged;
        _keyHandlerService.DiagnosticEvent += OnDiagnosticEvent;
        _hotkeyHandler.Execution.Failed += OnActionFailed;
        _barcodeHandler.Execution.Failed += OnActionFailed;
        _sequenceHandler.Execution.Failed += OnActionFailed;

        _pageScope = _keyHandlerService.CreateScope("Main diagnostics page");
        _gestureRegistrations.Add(_pageScope.RegisterHandlers(batch =>
        {
            batch.Add(_keyDisplayHandler, priority: 100);
            batch.Add(_barcodeHandler, priority: 50);
            batch.Add(_sequenceHandler, priority: 25);
            batch.Add(_hotkeyHandler);
        }));
        RefreshShortcut();

        RegisterGestures();
        TryRegisterGlobalHotkey();
        CaptureScopeSwitch.IsToggled = true;
        UpdatePipelineStatus();
#if WINDOWS
        WindowsRuntimeIntegration.TryStart(this, _keyHandlerService, _globalHotkeyService);
#endif
#if ANDROID && KEYBOARD_INTEGRATION
        Android.Util.Log.Info(
            "GKC.Integration",
            $"Ready;Views={_keyHandlerService.PlatformViewCount}");
#endif
    }

    protected override void OnDisappearing()
    {
        RevealSwitch.IsToggled = false;
        ReleaseCaptureSuspension();
        _globalHotkeyRegistration?.Dispose();
        _globalHotkeyRegistration = null;

        foreach (var registration in _gestureRegistrations)
            registration.Dispose();
        _gestureRegistrations.Clear();

        _pageScope?.Dispose();
        _pageScope = null;
        _keyDisplayHandler.KeyPressed -= OnKeyPressed;
        _barcodeHandler.ScanCompleted -= OnScanCompleted;
        _barcodeHandler.ScanRejected -= OnScanRejected;
        _devices.DeviceConnected -= OnDeviceChanged;
        _devices.DeviceDisconnected -= OnDeviceChanged;
        _devices.DeviceChanged -= OnDeviceChanged;
        _sequenceHandler.ProgressChanged -= OnSequenceProgressChanged;
        _sequenceHandler.CancelPendingSequences();
        _keyHandlerService.DiagnosticEvent -= OnDiagnosticEvent;
        _hotkeyHandler.Execution.Failed -= OnActionFailed;
        _barcodeHandler.Execution.Failed -= OnActionFailed;
        _sequenceHandler.Execution.Failed -= OnActionFailed;
        UpdatePipelineStatus();
        _operation?.Cancel();
        base.OnDisappearing();
    }

    private void RefreshShortcut()
    {
        if (_shortcuts.TryGetGesture("diagnostics.clear", out var gesture))
            ShortcutLabel.Text = $"{gesture} clears the diagnostic stream.";
    }

    private void OnResetShortcuts(object? sender, EventArgs e)
    {
        if (_operation is not null) return;
        _shortcuts.Reset();
        RefreshShortcut();
        CaptureStatus.Text = "Default shortcuts restored.";
    }

    private void OnCancelCapture(object? sender, EventArgs e) => _operation?.Cancel();

    private async void OnChangeShortcut(object? sender, EventArgs e) => await CaptureAsync(false);

    private async void OnCalibrate(object? sender, EventArgs e) => await CaptureAsync(true);

    private async Task CaptureAsync(bool calibrate)
    {
        if (_operation is not null || _pageScope is null) return;
        using var operation = new CancellationTokenSource();
        _operation = operation;
        CancelCapture.IsVisible = true;
        try
        {
            KeyboardDeviceFilter? filter = null;
#if WINDOWS || ANDROID
            filter = KeyboardPageScope.ForWindow(Window);
#endif
            if (calibrate)
            {
                CaptureStatus.Text = "Scan three codes with Enter or Tab. Esc cancels.";
                var result = await _calibration.CalibrateAsync(new() { SampleCount = 3, Filter = filter }, operation.Token);
                CaptureStatus.Text = result.Status == GestureCaptureStatus.Success
                    ? $"P95 {result.P95Milliseconds:F1} ms · Suggested timeout {result.CreateSuggestedProfile("Trial").InterCharacterTimeout.TotalMilliseconds:F0} ms"
                    : result.Status.ToString();
            }
            else
            {
                CaptureStatus.Text = "Press a new shortcut or Esc to cancel.";
                var result = await _reader.CaptureAsync(new() { Filter = filter }, operation.Token);
                if (operation.IsCancellationRequested || result.Gesture is not { } gesture)
                    CaptureStatus.Text = result.Status.ToString();
                else if (_shortcuts.TryGetGesture("diagnostics.clear", out var current) && current == gesture)
                    CaptureStatus.Text = "Shortcut unchanged.";
                else if (_keyHandlerService is Core.Services.KeyHandlerService inspector &&
                    inspector.GetRegisteredBindings().Any(binding => binding.Gesture == gesture))
                    CaptureStatus.Text = "That shortcut is already in use.";
                else
                    CaptureStatus.Text = _shortcuts.TryRebind("diagnostics.clear", gesture)
                        ? "Shortcut updated." : "Shortcut conflict.";
                RefreshShortcut();
            }
        }
        catch (Exception ex)
        {
            CaptureStatus.Text = $"Capture failed ({ex.GetType().Name}).";
        }
        finally
        {
            CancelCapture.IsVisible = false;
            _operation = null;
        }
    }

    private void RegisterGestures()
    {
        _gestureRegistrations.Add(_hotkeyHandler.RegisterHotkey(
            new KeyBinding(new KeyGesture(KeyboardKey.Enter), KeyLocation.Numpad),
            () => ShowMessage("Numeric keypad Enter activated.")));
        _gestureRegistrations.Add(_hotkeyHandler.RegisterHotkey(
            new KeyGesture(KeyboardKey.F2),
            ToggleTestButton));
        _gestureRegistrations.Add(_hotkeyHandler.RegisterHotkey("Ctrl+S", () =>
            ShowMessage($"Changes saved at {TimeProvider.System.GetLocalNow():HH:mm:ss}.")));
        _gestureRegistrations.Add(_hotkeyHandler.RegisterHotkey("Escape", () =>
            ShowMessage("Operation cancelled.")));
        _gestureRegistrations.Add(_sequenceHandler.RegisterSequence(
            ["Ctrl+K", "Ctrl+C"],
            () => ShowMessage("Short Ctrl+K, Ctrl+C sequence completed."),
            TimeSpan.FromSeconds(1.5)));
        _gestureRegistrations.Add(_sequenceHandler.RegisterSequence(
            ["Ctrl+K", "Ctrl+C", "Ctrl+D"],
            () => ShowMessage("Longest Ctrl+K, Ctrl+C, Ctrl+D sequence completed."),
            TimeSpan.FromSeconds(1.5)));
    }

    private void OnActionFailed(object? sender, KeyboardActionError error) =>
        MainThread.BeginInvokeOnMainThread(() => ShowMessage($"{error.Operation} failed: {error.Exception.GetType().Name}"));

    private void TryRegisterGlobalHotkey()
    {
        if (!_globalHotkeyService.IsSupported)
        {
            GlobalHotkeyStatusLabel.Text = "Not supported on this platform";
            return;
        }

        if (!_globalHotkeyService.IsAttached)
        {
            GlobalHotkeyStatusLabel.Text = "Supported; waiting for a native window";
            return;
        }

        try
        {
            _globalHotkeyRegistration = _globalHotkeyService.RegisterHotkey(
                "Ctrl+Alt+G",
                () => ShowMessage("Windows OS-global Ctrl+Alt+G activated."));
            GlobalHotkeyStatusLabel.Text = "Ctrl+Alt+G registered (Windows)";
        }
        catch (InvalidOperationException exception)
        {
            GlobalHotkeyStatusLabel.Text = $"Registration failed: {exception.Message}";
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            GlobalHotkeyStatusLabel.Text = $"Registration failed: {exception.Message}";
        }
    }

    private void OnKeyPressed(object? sender, KeyEventArgs key)
    {
        var started = Stopwatch.GetTimestamp();
        var generation = Volatile.Read(ref _visibilityGeneration);
        var visible = _reveal && key.FocusKind != KeyboardFocusKind.Password;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_pageScope is null || generation != _visibilityGeneration) return;
            if (visible && _probe is { } target && key.EventType == KeyboardEventType.KeyDown
                && KeyGesture.TryFromEvent(key, out var actual))
            {
                ProbeResult.Text = actual == target ? $"Matched {target}" : $"Received {actual} · waiting for {target}";
                if (actual == target) _probe = null;
            }
            LatencyLabel.Text = _statistics.ObserveDispatch(started);
            var displayText = key.Key is KeyboardKey.Character or KeyboardKey.None ? key.Text : null;
            KeyPressedLabel.Text = visible ? DisplayControls(displayText ?? key.ToString()) : "Input hidden";
            KeyMetadataLabel.Text = visible
                ? $"{key.Platform} · {key.EventType} · native={key.NativeKeyCode} · scan={key.NativeScanCode} · location={key.Location} · device={key.Device?.Id}"
                : $"{key.Platform} · {key.EventType}";
        });
    }

    private static string DisplayControls(string text) =>
        string.Concat(text.Select(c => char.IsControl(c) ? $"<U+{(int)c:X4}>" : c.ToString()));

    private void OnTestShortcut(object? sender, EventArgs args)
    {
        _probe = null;
        if (!_reveal) ProbeResult.Text = "Enable input display to test a shortcut.";
        else if (!KeyGesture.TryParse(ProbeInput.Text, out var gesture)) ProbeResult.Text = "Enter a valid shortcut.";
        else
        {
            ProbeInput.Unfocus();
            _probe = gesture;
            ProbeResult.Text = $"Waiting for {gesture}";
        }
    }

    private void OnRevealChanged(object? sender, ToggledEventArgs args)
    {
        _reveal = args.Value;
        Interlocked.Increment(ref _visibilityGeneration);
        if (_reveal) return;
        _probe = null;
        ProbeInput.Text = string.Empty;
        ProbeResult.Text = "Enable input display to test a shortcut.";
        KeyPressedLabel.Text = "Input hidden";
        KeyMetadataLabel.Text = string.Empty;
        ScannedCodeLabel.Text = "Input hidden";
        ScanMetadataLabel.Text = string.Empty;
    }

    private void OnInspectClicked(object? sender, EventArgs args) => Inspect();

    private void Inspect()
    {
        DevicesLabel.Text = !_devices.IsSupported ? "Keyboard inventory unavailable on this platform"
            : "Devices · " + string.Join(", ", _devices.Devices.Select(d => $"#{d.Id} {(d.IsExternal ? "external" : "internal")}"));
        if (_keyHandlerService is not Core.Services.KeyHandlerService service) return;
        BindingsLabel.Text = "Active shortcuts · " + string.Join(", ", service.GetRegisteredBindings()
            .Select(binding => binding.Location is null ? binding.Gesture.ToString() : $"{binding.Gesture} ({binding.Location})"));
        var conflicts = service.GetBindingConflicts();
        ConflictsLabel.Text = conflicts.Count == 0 ? "No overlapping shortcuts"
            : "Potential conflicts · " + string.Join(", ", conflicts.Select(c => c.First.Gesture));
    }

    private async void OnExportClicked(object? sender, EventArgs args)
    {
        try
        {
            await Clipboard.Default.SetTextAsync(_statistics.Export());
            ShowMessage("Copied aggregate counters. No keystrokes or device IDs included.");
        }
        catch (Exception error) { ShowMessage($"Clipboard unavailable ({error.GetType().Name})."); }
    }

    private void OnScanRejected(object? sender, ScanRejection rejection)
    {
#if ANDROID && KEYBOARD_INTEGRATION
        Android.Util.Log.Info("GKC.Integration", $"Scan rejected: {rejection.Reason}");
#endif
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _statistics.Reject();
            ScanMetadataLabel.Text = $"Rejected · {rejection.ProfileName} · {rejection.Reason}";
        });
    }

    private void OnDeviceChanged(object? sender, KeyboardDeviceInfo device) =>
        MainThread.BeginInvokeOnMainThread(UpdatePipelineStatus);

    private void OnScanCompleted(object? sender, BarcodeScanResult result)
    {
        var generation = Volatile.Read(ref _visibilityGeneration);
        var visible = _reveal;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_pageScope is null || generation != _visibilityGeneration) return;
            ScannedCodeLabel.Text = visible ? DisplayControls(result.Value) : "Scan accepted";
            ScanMetadataLabel.Text = _statistics.ObserveScan(result);
        });
    }

    private void OnDiagnosticEvent(object? sender, KeyboardDiagnosticEventArgs diagnostic)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            var message =
                $"{diagnostic.Timestamp:HH:mm:ss.fff} {diagnostic.Stage,-10} " +
                $"{diagnostic.Platform,-11} key={diagnostic.NormalizedKey ?? "-"} " +
                $"native={diagnostic.NativeKeyCode}/{diagnostic.NativeScanCode} " +
                $"action={diagnostic.NativeAction ?? "-"} repeat={diagnostic.RepeatCount}";
            if (!string.IsNullOrWhiteSpace(diagnostic.Reason))
                message += $" reason={diagnostic.Reason}";

            _diagnostics.Insert(0, message);
            while (_diagnostics.Count > MAX_DIAGNOSTIC_ENTRIES)
                _diagnostics.RemoveAt(_diagnostics.Count - 1);
        });
    }

    private void OnSequenceProgressChanged(object? sender, EventArgs e)
    {
        var progress = _sequenceHandler.GetProgressSnapshot();
        MainThread.BeginInvokeOnMainThread(() =>
        {
            SequenceStatusLabel.Text = progress.Count == 0
                ? "No pending sequence."
                : string.Join(
                    " · ",
                    progress.Select(item =>
                        $"{item.Sequence}: {item.MatchedGestureCount}/{item.GestureCount}"));
        });
    }

    private void OnCancelSequenceClicked(object? sender, EventArgs e)
    {
        var cancelled = _sequenceHandler.CancelPendingSequences();
        ShowMessage(cancelled
            ? "Pending sequence cancelled."
            : "No sequence was pending.");
    }

    private void OnCaptureScopeToggled(object? sender, ToggledEventArgs e)
    {
        if (_pageScope is not null)
            _pageScope.IsEnabled = e.Value;
        UpdatePipelineStatus();
    }

    private void OnCaptureEntryFocused(object? sender, FocusEventArgs e)
    {
        _captureSuspension ??= _keyHandlerService.SuspendCapture();
        UpdatePipelineStatus();
    }

    private void OnCaptureEntryUnfocused(object? sender, FocusEventArgs e)
    {
        ReleaseCaptureSuspension();
        UpdatePipelineStatus();
    }

    private void ReleaseCaptureSuspension()
    {
        _captureSuspension?.Dispose();
        _captureSuspension = null;
    }

    private void ToggleTestButton()
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            CounterButton.IsEnabled = !CounterButton.IsEnabled;
            ShowMessage($"Test button {(CounterButton.IsEnabled ? "enabled" : "disabled")}.");
        });
    }

    private void OnCounterClicked(object? sender, EventArgs e)
    {
        _counter++;
        CounterButton.Text = $"Clicked {_counter} {(_counter == 1 ? "time" : "times")}";
        ShowMessage($"Button clicked at {TimeProvider.System.GetLocalNow():HH:mm:ss}.");
    }

    private void OnClearDiagnosticsClicked(object? sender, EventArgs e) => _diagnostics.Clear();

    private void ShowMessage(string message) =>
        MainThread.BeginInvokeOnMainThread(() => MessageLabel.Text = message);

    private void UpdatePipelineStatus()
    {
        Inspect();
        CaptureStateLabel.Text = _captureSuspension is null ? "Active" : "Suspended for text input";
        PipelineStateLabel.Text =
            (_devices.IsSupported ? $"keyboards={_devices.Devices.Count}, " : string.Empty) +
            $"views={_keyHandlerService.PlatformViewCount}, handlers={_keyHandlerService.HandlerCount}, " +
            $"page scope={(_pageScope?.IsEnabled == true ? "enabled" : "disabled")}";
    }
}
