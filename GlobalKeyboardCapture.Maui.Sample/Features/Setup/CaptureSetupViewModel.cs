using System.Windows.Input;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.Sample;

public sealed class CaptureSetupViewModel : BindableObject
{
    public ProfileExchangeViewModel Exchange { get; }
    public string[] Commands { get; }
    public string CommandId
    {
        get;
        set
        {
            if (Busy || string.IsNullOrEmpty(value) || field == value) return;
            field = value;
            _candidate = null;
            OnPropertyChanged();
            Status = "Capture a new combination for this command.";
            Refresh();
        }
    } = "diagnostics.clear";
    private readonly IKeyboardShortcutService _shortcuts;
    private readonly IKeyboardShortcutProfiles _profiles;
    private readonly IKeyboardBindingCatalog _catalog;
    private readonly KeyGestureReader _reader;
    private readonly ScannerCalibrationService _calibration;
    private readonly Dictionary<string, KeyboardShortcutProfile> _saved = [];
    private ScannerCalibrationResult? _trial;
    private KeyGesture? _candidate;
    private CancellationTokenSource? _operation;
    private string _selected = "Checkout";
    private string _status = "Choose a profile or start a calibration.";
    private double _progress;

    public CaptureSetupViewModel(IKeyboardShortcutService shortcuts, IKeyboardShortcutProfiles profiles,
        IKeyboardProfileImport imports, IKeyboardBindingCatalog catalog, KeyGestureReader reader, ScannerCalibrationService calibration)
    {
        _shortcuts = shortcuts;
        Commands = shortcuts.Export().Keys.Order(StringComparer.Ordinal).ToArray();
        Exchange = new(profiles, imports, catalog, () => Filter?.Invoke(), () => Selected, profile =>
        {
            _saved[Selected] = profile;
            _candidate = null;
            Status = "Profile updated.";
            Refresh();
        });
        _profiles = profiles;
        _catalog = catalog;
        _reader = reader;
        _calibration = calibration;
        Capture = new Command(async () => await RunAsync(false, false));
        Calibrate = new Command(async () => await RunAsync(true, false));
        Validate = new Command(async () => await RunAsync(true, true));
        Cancel = new Command(() => _operation?.Cancel());
        Apply = new Command(Commit);
        Reset = new Command(() =>
        {
            if (Busy) return;
            _saved.Remove(Selected);
            Activate();
        });
    }

    internal Func<KeyboardDeviceFilter?>? Filter { get; set; }
    public string[] Names { get; } = ["Checkout", "Inventory"];
    public string Selected
    {
        get => _selected;
        set
        {
            if (string.IsNullOrEmpty(value) || _selected == value || Busy) return;
            _selected = value;
            OnPropertyChanged();
            Activate();
        }
    }

    public ICommand Capture { get; }
    public ICommand Apply { get; }
    public ICommand Reset { get; }
    public ICommand Calibrate { get; }
    public ICommand Validate { get; }
    public ICommand Cancel { get; }
    public bool Busy => _operation is not null;
    public bool Ready => !Busy;
    public bool CanApply => _candidate.HasValue && Ready;
    public bool CanValidate => _trial is not null && Ready;
    public string Current => _shortcuts.TryGetGesture(CommandId, out var gesture) ? gesture.ToString() : "Unassigned";
    public string Status { get => _status; private set { _status = value; OnPropertyChanged(); } }
    public double Fraction { get => _progress; private set { _progress = value; OnPropertyChanged(); } }
    public string Summary { get; private set; } = "Collect three codes, then validate with three fresh samples.";

    internal void Stop()
    {
        Exchange.Clear();
        Filter = null;
        _operation?.Cancel();
        _candidate = null;
        Refresh();
    }

    internal void Refresh()
    {
        OnPropertyChanged(nameof(Current));
        OnPropertyChanged(nameof(CanApply));
        OnPropertyChanged(nameof(CanValidate));
        OnPropertyChanged(nameof(Busy));
        OnPropertyChanged(nameof(Ready));
        OnPropertyChanged(nameof(Summary));
    }

    private void Activate()
    {
        _candidate = null;
        Exchange.Clear();
        var profile = _saved.GetValueOrDefault(Selected) ??
            new KeyboardShortcutProfile(Selected, Selected, new Dictionary<string, string>());
        var result = _profiles.TryActivate(profile);
        Status = result.Success ? $"{Selected} profile active." : string.Join(", ", result.Issues.Values);
        Refresh();
    }

    private bool InUse(KeyGesture gesture) =>
        _catalog.FindBindings(new KeyBinding(gesture), Filter?.Invoke()).Count != 0;

    private void Commit()
    {
        if (!CanApply || _candidate is not { } gesture) return;
        if (InUse(gesture) || !_shortcuts.TryRebind(CommandId, gesture))
            Status = "Shortcut conflict. Capture another combination.";
        else
        {
            _saved[Selected] = _profiles.ExportProfile(Selected, Selected);
            Status = $"Saved in {Selected} for this session.";
        }
        _candidate = null;
        Refresh();
    }

    private async Task RunAsync(bool calibrate, bool validate)
    {
        if (Busy || Filter is null) return;
        using var operation = new CancellationTokenSource();
        _operation = operation;
        _candidate = null;
        Refresh();
        try
        {
            var filter = Filter();
            if (!calibrate)
            {
                Status = "Press a shortcut or Esc to cancel.";
                var key = await _reader.CaptureAsync(new() { Filter = filter }, operation.Token);
                if (operation.IsCancellationRequested || key.Gesture is not { } gesture) Status = key.Status.ToString();
                else if (Current == gesture.ToString()) Status = "Already assigned.";
                else if (InUse(gesture)) Status = "Gesture or sequence prefix in use.";
                else
                {
                    _candidate = gesture;
                    Status = $"{gesture} available. Apply to confirm.";
                }
                return;
            }

            Fraction = 0;
            Status = "Scan three test codes ending in Enter or Tab. Esc cancels.";
            var progress = new Progress<ScannerCalibrationProgress>(p =>
            {
                if (_operation != operation) return;
                Fraction = (double)p.Accepted / p.Requested;
                Status = $"{p.Accepted}/{p.Requested} accepted · {p.Discarded} discarded  {p.Reason}";
            });
            var result = await _calibration.CalibrateAsync(new ScannerCalibrationOptions
            {
                SampleCount = 3,
                Filter = filter,
                Progress = progress,
                MaxDiscardedSamples = 2
            }, operation.Token);
            if (operation.IsCancellationRequested || result.Status != GestureCaptureStatus.Success)
            {
                Status = result.Status.ToString();
                return;
            }
            Fraction = 1;
            if (validate && _trial is not null)
            {
                var validation = _trial.Validate(result);
                Status = validation.IsValid ? "Validation passed." :
                    $"Validation failed · {validation.FailureReason} · maximum {validation.ObservedMaximum:F1} ms · expected {validation.ExpectedTimeout:F1} ms";
            }
            else
            {
                _trial = result;
                var suggested = result.CreateSuggestedProfile("Trial");
                Summary = $"Median {result.MedianMilliseconds:F1} ms · P95 {result.P95Milliseconds:F1} ms · P99 {result.P99Milliseconds:F1} ms\n" +
                    $"Length {result.MinimumLength}–{result.MaximumLength} · {result.Terminator} · Suggested timeout {suggested.InterCharacterTimeout.TotalMilliseconds:F0} ms";
                Status = "Suggestion ready. Validate with three different samples.";
            }
        }
        catch (Exception error) { Status = $"Capture unavailable ({error.GetType().Name})."; }
        finally
        {
            _operation = null;
            Refresh();
        }
    }
}
