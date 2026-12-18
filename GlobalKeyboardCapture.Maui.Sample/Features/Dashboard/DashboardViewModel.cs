using System.Collections.ObjectModel;
using System.Diagnostics;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Sample.Diagnostics;

namespace GlobalKeyboardCapture.Maui.Sample;

public sealed class DashboardViewModel : BindableObject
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

    public CaptureSetupViewModel Setup { get; }
    private readonly IKeyboardHealthDetails _health;
    private readonly IKeyboardRouting _routing;
    private readonly IKeyboardBindingCatalog _catalog;
    public ObservableCollection<string> Diagnostics => _diagnostics;
    public Command InspectCommand { get; }
    public Command ExportCommand { get; }
    public Command CancelSequenceCommand { get; }
    public Command CounterCommand { get; }
    public DashboardViewModel(
        CaptureSetupViewModel setup,
        IKeyboardHealthDetails health,
        IKeyboardRouting routing,
        IKeyboardBindingCatalog catalog,
        IKeyHandlerService keyHandlerService,
        IGlobalHotkeyService globalHotkeyService,
        IKeyboardDeviceService devices,
        KeyboardHandlerFactory handlerFactory)
    {
        ClearLogCommand = new Command(() => _diagnostics.Clear());
        Setup = setup;
        _routing = routing;
        _health = health;
        _catalog = catalog;
        InspectCommand = new Command(UpdatePipelineStatus);
        ExportCommand = new Command(async () => await ExportAsync());
        CancelSequenceCommand = new Command(CancelSequence);
        CounterCommand = new Command(CountClick);
        _devices = devices;
        _keyHandlerService = keyHandlerService;
        _globalHotkeyService = globalHotkeyService;
        _barcodeHandler = handlerFactory.CreateBarcodeHandler();
        _hotkeyHandler = handlerFactory.CreateHotkeyHandler();
        _sequenceHandler = handlerFactory.CreateSequenceHandler();


        PlatformLabel = DeviceInfo.Platform.ToString();
        UpdatePipelineStatus();
    }

    public void Start()
    {
#if KEYBOARD_INTEGRATION
        Reveal = true;
#endif
        if (_pageScope is not null)
            return;

        _keyDisplayHandler.KeyPressed += OnKeyPressed;
        _barcodeHandler.ProgressChanged += OnScannerProgress;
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
        Setup.Refresh();

        RegisterGestures();
        TryRegisterGlobalHotkey();
        ScopeEnabled = true;
        UpdatePipelineStatus();
#if ANDROID && KEYBOARD_INTEGRATION
        Android.Util.Log.Info(
            "GKC.Integration",
            $"Ready;Views={_keyHandlerService.PlatformViewCount}");
#endif
    }

    public void Stop()
    {
        Reveal = false;
        ReleaseCaptureSuspension();
        _globalHotkeyRegistration?.Dispose();
        _globalHotkeyRegistration = null;

        foreach (var registration in _gestureRegistrations)
            registration.Dispose();
        _gestureRegistrations.Clear();

        _pageScope?.Dispose();
        _pageScope = null;
        _keyDisplayHandler.KeyPressed -= OnKeyPressed;
        _barcodeHandler.ProgressChanged -= OnScannerProgress;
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
        Setup.Stop();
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
            GlobalHotkeyStatusLabel = "Not supported on this platform";
            return;
        }

        if (!_globalHotkeyService.IsAttached)
        {
            GlobalHotkeyStatusLabel = "Supported; waiting for a native window";
            return;
        }

        try
        {
            _globalHotkeyRegistration = _globalHotkeyService.RegisterHotkey(
                "Ctrl+Alt+G",
                () => ShowMessage("Windows OS-global Ctrl+Alt+G activated."));
            GlobalHotkeyStatusLabel = "Ctrl+Alt+G registered (Windows)";
        }
        catch (InvalidOperationException exception)
        {
            GlobalHotkeyStatusLabel = $"Registration failed: {exception.Message}";
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            GlobalHotkeyStatusLabel = $"Registration failed: {exception.Message}";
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
                ProbeResult = actual == target ? $"Matched {target}" : $"Received {actual} · waiting for {target}";
                if (actual == target) _probe = null;
            }
            LatencyLabel = _statistics.ObserveDispatch(started);
            var displayText = key.Key is KeyboardKey.Character or KeyboardKey.None ? key.Text : null;
            KeyPressedLabel = visible ? DisplayControls(displayText ?? key.ToString()) : "Input hidden";
            KeyMetadataLabel = visible
                ? $"{key.Platform} · {key.EventType} · native={key.NativeKeyCode} · scan={key.NativeScanCode} · location={key.Location} · device={key.Device?.Id}"
                : $"{key.Platform} · {key.EventType}";
        });
    }

    private static string DisplayControls(string text) =>
        string.Concat(text.Select(c => char.IsControl(c) ? $"<U+{(int)c:X4}>" : c.ToString()));

    public void TestShortcut()
    {
        _probe = null;
        if (!_reveal) ProbeResult = "Enable input display to test a shortcut.";
        else if (!KeyGesture.TryParse(ProbeText, out var gesture)) ProbeResult = "Enter a valid shortcut.";
        else
        {

            _probe = gesture;
            var origin = new KeyEventArgs { WindowId = Setup.Filter?.Invoke()?.WindowId ?? 0, Key = gesture.Key };
            var route = _routing.Explain(new KeyBinding(gesture), origin);
            ProbeResult = $"Waiting for {gesture} · " + string.Join(" · ", route
                .Where(item => item.Reason != KeyboardRouteReason.Unbound)
                .Select(item => $"{item.Scope ?? "App"} {item.Reason}"));
        }
    }

    public bool Reveal
    {
        get => _reveal;
        set
        {
            if (_reveal == value) return;
            _reveal = value;
            OnPropertyChanged();
            RevealChanged();
        }
    }

    private void RevealChanged()
    {
        Interlocked.Increment(ref _visibilityGeneration);
        if (_reveal) return;
        _probe = null;
        ProbeText = string.Empty;
        ProbeResult = "Enable input display to test a shortcut.";
        KeyPressedLabel = "Input hidden";
        KeyMetadataLabel = string.Empty;
        ScannedCodeLabel = "Input hidden";
        ScanMetadataLabel = string.Empty;
    }



    private void Inspect()
    {
        DevicesLabel = !_devices.IsSupported ? "Keyboard inventory unavailable on this platform"
            : "Devices · " + string.Join(", ", _devices.Devices.Select(d => $"#{d.Id} {(d.IsExternal ? "external" : "internal")}"));
        var service = _catalog;
        BindingsLabel = "Active shortcuts · " + string.Join(", ", service.GetRegisteredBindings()
            .Select(binding => binding.Location is null ? binding.Gesture.ToString() : $"{binding.Gesture} ({binding.Location})"));
        var conflicts = service.AnalyzeConflicts();
        ConflictsLabel = conflicts.Count == 0 ? "No overlapping shortcuts"
            : "Potential conflicts · " + string.Join(", ", conflicts.Select(c => c.First.Gesture));
    }

    private async Task ExportAsync()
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
            ScanMetadataLabel = $"Rejected · {rejection.ProfileName} · {rejection.Reason}";
        });
    }

    private void OnDeviceChanged(object? sender, KeyboardDeviceInfo device) =>
        MainThread.BeginInvokeOnMainThread(UpdatePipelineStatus);

    private void OnScannerProgress(object? sender, ScannerProgress progress) =>
        MainThread.BeginInvokeOnMainThread(() => ScannerState = $"{progress.Stage} · {progress.CharacterCount} characters");

    private void OnScanCompleted(object? sender, BarcodeScanResult result)
    {
        var generation = Volatile.Read(ref _visibilityGeneration);
        var visible = _reveal;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_pageScope is null || generation != _visibilityGeneration) return;
            ScannedCodeLabel = visible ? DisplayControls(result.Value) : "Scan accepted";
            ScanMetadataLabel = _statistics.ObserveScan(result);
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
            SequenceStatusLabel = progress.Count == 0
                ? "No pending sequence."
                : string.Join(
                    " · ",
                    progress.Select(item =>
                        $"{item.Sequence}: {item.MatchedGestureCount}/{item.GestureCount}"));
        });
    }

    private void CancelSequence()
    {
        var cancelled = _sequenceHandler.CancelPendingSequences();
        ShowMessage(cancelled
            ? "Pending sequence cancelled."
            : "No sequence was pending.");
    }

    public bool ScopeEnabled
    {
        get => _pageScope?.IsEnabled == true;
        set
        {
            if (_pageScope is not null) _pageScope.IsEnabled = value;
            OnPropertyChanged();
            UpdatePipelineStatus();
        }
    }

    public void Suspend()
    {
        _captureSuspension ??= _keyHandlerService.SuspendCapture();
        UpdatePipelineStatus();
    }

    public void Resume()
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
            CounterEnabled = !CounterEnabled;
            ShowMessage($"Test button {(CounterEnabled ? "enabled" : "disabled")}.");
        });
    }

    private void CountClick()
    {
        _counter++;
        CounterButton = $"Clicked {_counter} {(_counter == 1 ? "time" : "times")}";
        ShowMessage($"Button clicked at {TimeProvider.System.GetLocalNow():HH:mm:ss}.");
    }

    private void ShowMessage(string message) =>
        MainThread.BeginInvokeOnMainThread(() => MessageLabel = message);

    private void UpdatePipelineStatus()
    {
        Inspect();
        var details = _health.GetDetailedSnapshot();
        var health = details.Summary;
        CaptureStateLabel = health.IsSuspended ? "Suspended" : health.IsCapturing ? "Active" : "Waiting for window";
        Health = $"Scopes {health.ActiveScopeCount} · Pending {health.PendingAsyncActions} · Dropped {health.DroppedEvents} · Scans {health.CompletedScans} · Rejected {health.RejectedScans} · Capacity per queue {details.QueueCapacity}";
        var causes = details.Rejections.Where(pair => pair.Value > 0).Select(pair => $"{pair.Key} {pair.Value}")
            .Concat(details.Interruptions.Where(pair => pair.Value > 0).Select(pair => $"{pair.Key} {pair.Value}"));
        HealthReasons = string.Join(" · ", causes);
        PipelineStateLabel =
            (_devices.IsSupported ? $"keyboards={_devices.Devices.Count}, " : string.Empty) +
            $"views={_keyHandlerService.PlatformViewCount}, handlers={_keyHandlerService.HandlerCount}, " +
            $"page scope={(_pageScope?.IsEnabled == true ? "enabled" : "disabled")}";
    }

    public bool CounterEnabled { get; private set { field = value; OnPropertyChanged(); } } = true;
    public string BindingsLabel { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string CaptureStateLabel { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string ConflictsLabel { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string CounterButton { get; private set { field = value; OnPropertyChanged(); } } = "Test button";
    public string DevicesLabel { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string GlobalHotkeyStatusLabel { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string HealthReasons { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string Health { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string KeyMetadataLabel { get; private set { field = value; OnPropertyChanged(); } } = "Native metadata will appear here.";
    public string KeyPressedLabel { get; private set { field = value; OnPropertyChanged(); } } = "Press a physical keyboard key…";
    public string LatencyLabel { get; private set { field = value; OnPropertyChanged(); } } = "Waiting for keyboard input";
    public string MessageLabel { get; private set { field = value; OnPropertyChanged(); } } = "Waiting for an action…";
    public string PipelineStateLabel { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string PlatformLabel { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string ProbeText { get; set { field = value; OnPropertyChanged(); } } = "";
    public string ProbeResult { get; private set { field = value; OnPropertyChanged(); } } = "Enable input display to test a shortcut.";
    public string ScanMetadataLabel { get; private set { field = value; OnPropertyChanged(); } } = "Profile: Retail (Enter terminator, 5–128 characters, speed validation).";
    public string ScannedCodeLabel { get; private set { field = value; OnPropertyChanged(); } } = "No completed scan yet.";
    public string ScannerState { get; private set { field = value; OnPropertyChanged(); } } = "";
    public string SequenceStatusLabel { get; private set { field = value; OnPropertyChanged(); } } = "No pending sequence.";
}
