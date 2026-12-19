using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.Docs;

internal static class ScenarioExamples
{
    #region capture26
    public static void ConfigureRepeats(KeyHandlerOptions options)
    {
        options.ScannerMatchPolicy = ScannerMatchPolicy.LongestMatch;
        options.InvalidExtensionPolicy = InvalidExtensionPolicy.Replay;
        options.DuplicateScanPolicy = DuplicateScanPolicy.Report;
        options.DuplicateHistoryLifetime = DuplicateHistoryLifetime.Reader;
        options.DuplicateScanWindow = TimeSpan.FromMilliseconds(100);
    }

    public static KeyboardConflictPage Inspect(IKeyboardConflictQueries queries, int offset) =>
        queries.FindConflicts(new KeyboardConflictQuery { MaxResults = 20, Offset = offset });
    #endregion

    #region scanner25
    public static void ConfigureScanner(KeyHandlerOptions options)
    {
        var profile = new BarcodeScannerProfile("checkout")
        {
            MinLength = 8,
            MaxLength = 32,
            Validation = BarcodeValidation.Gtin
        };
        profile.Transformations.Add(new RemovePrefixTransformation("]E0"));
        options.BarcodeProfiles.Add(profile);
        options.DuplicateScanPolicy = DuplicateScanPolicy.Report;
        options.DuplicateScanWindow = TimeSpan.FromMilliseconds(300);
    }
    #endregion

    #region shortcuts25
    public static ShortcutProfileResult Restore(IKeyboardShortcutProfiles profiles, string json)
        => profiles.TryActivateJson(json);

    public static string Save(IKeyboardShortcutProfiles profiles)
        => KeyboardShortcutJson.Serialize(profiles.ExportProfile("checkout", "Checkout"));
    #endregion

    #region profiles24
    public static ShortcutProfileResult ActivateCheckout(IKeyboardShortcutProfiles profiles)
    {
        var shortcuts = new Dictionary<string, string> { ["diagnostics.clear"] = "F9" };
        var profile = new KeyboardShortcutProfile("checkout", "Checkout", shortcuts);
        return profiles.TryActivate(profile);
    }
    #endregion

    #region calibration24
    public static async Task<BarcodeScannerProfile?> SuggestAsync(
        ScannerCalibrationService calibration,
        IProgress<ScannerCalibrationProgress> progress,
        CancellationToken cancellationToken)
    {
        var options = new ScannerCalibrationOptions
        {
            SampleCount = 3,
            MaxDiscardedSamples = 1,
            Progress = progress,
            Concurrency = TemporaryCapturePolicy.RejectIfBusy
        };
        var initial = await calibration.CalibrateAsync(options, cancellationToken);
        if (initial.Status != GestureCaptureStatus.Success) return null;
        var validation = await calibration.CalibrateAsync(options, cancellationToken);
        return initial.AcceptsValidation(validation) ? initial.CreateSuggestedProfile("Checkout") : null;
    }
    #endregion

    #region hotkeys
    public static IDisposable RegisterSaveHotkey(HotkeyHandler hotkeys, Action save) =>
        hotkeys.RegisterHotkey(
            new KeyGesture('S', KeyModifiers.Control),
            save);
    #endregion

    #region scanner
    public static BarcodeScannerProfile CreateScannerProfile(int deviceId) =>
        new("Checkout scanner")
        {
            DeviceId = deviceId,
            MinLength = 8,
            MaxLength = 128,
            InterCharacterTimeout = TimeSpan.FromMilliseconds(80),
            MaxAverageInterCharacterDelay = TimeSpan.FromMilliseconds(35),
            Prefix = "]C1",
            RequirePrefix = true,
            StripPrefix = true
        };
    #endregion

    #region kiosk
    public static IKeyboardCaptureScope CreateCheckoutScope(
        IKeyHandlerService service,
        BarcodeHandler scanner,
        HotkeyHandler hotkeys)
    {
        var scope = service.CreateScope("Checkout");
        scope.RegisterHandler(scanner, priority: 100);
        scope.RegisterHandler(hotkeys, priority: 50);
        return scope;
    }
    #endregion

    #region sequences
    public static KeySequenceHandler CreateSequenceHandler(Action comment, Action uncomment)
    {
        var sequences = new KeySequenceHandler(SequenceOverlapPolicy.PreferLongest);
        sequences.RegisterSequence(["Ctrl+K", "Ctrl+C"], comment);
        sequences.RegisterSequence(["Ctrl+K", "Ctrl+U"], uncomment);
        sequences.ProgressChanged += (_, _) =>
        {
            IReadOnlyList<KeySequenceProgress> progress = sequences.GetProgressSnapshot();
            _ = progress;
        };
        return sequences;
    }
    #endregion

    #region device-routing
    public static IKeyboardCaptureScope ReserveExternalAndroidScanner(
        IKeyHandlerService service,
        BarcodeHandler scanner,
        int deviceId)
    {
        var scopeFilter = new KeyboardDeviceFilter(
            isExternal: true,
            platform: KeyboardPlatform.Android);
        var scope = service.CreateScope(scopeFilter, "Dedicated scanner");
        scope.RegisterHandler(scanner, new KeyboardDeviceFilter(deviceId: deviceId));
        return scope;
    }
    #endregion

    #region multi-window
    public static (IDisposable First, IDisposable Second) AttachWindows(
        IKeyHandlerService service,
        object firstNativeWindow,
        object secondNativeWindow) =>
        (service.AttachPlatformView(firstNativeWindow),
         service.AttachPlatformView(secondNativeWindow));
    #endregion

    #region metrics
    public static KeyHandlerOptions CreateObservedOptions() => new()
    {
        EnableMetrics = true,
        EnableDiagnostics = false
    };

    public static string MeterName => KeyboardMetrics.MeterName;
    #endregion

    public static IDisposable RegisterNumericConfirm(HotkeyHandler hotkeys, Action confirm) =>
        hotkeys.RegisterHotkey(new KeyBinding(KeyGesture.Parse("Ctrl+Enter"), KeyLocation.Numpad), confirm);

    public static KeyboardRecorder CreatePrivateRecorder() => new(capacity: 128);
}
