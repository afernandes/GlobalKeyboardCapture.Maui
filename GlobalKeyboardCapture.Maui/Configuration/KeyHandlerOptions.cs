namespace GlobalKeyboardCapture.Maui.Configuration;
/// <summary>
/// Configures keyboard dispatch, diagnostics, repeat handling, and barcode scanning.
/// </summary>
public class KeyHandlerOptions
{
    /// <summary>Focus filtering for the application pipeline. Defaults to always.</summary>
    public Core.Execution.KeyboardFocusPolicy FocusPolicy { get; set; }

    /// <summary>Controls incomplete scanner and sequence input on focus exclusion. Defaults to preserving progress.</summary>
    public Core.Execution.FocusInterruptionPolicy FocusInterruption { get; set; }

    /// <summary>Controls partial input across exclusive and bubbling route changes.</summary>
    public Core.Execution.ScopeInterruptionPolicy ScopeInterruption { get; set; }

    /// <summary>Isolation of sequence progress. The default resets on source change.</summary>
    public Core.Models.SequenceIsolationMode SequenceIsolation { get; set; }

    /// <summary>Optional handling of consecutive repeated values. Defaults to Allow.</summary>
    public DuplicateScanPolicy DuplicateScanPolicy { get; set; }
    /// <summary>Exclusive repeat window. Applies per handler, source connection and profile.</summary>
    public TimeSpan DuplicateScanWindow { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Choose whether separate operations on one reader share the duplicate history.</summary>
    public DuplicateHistoryLifetime DuplicateHistoryLifetime { get; set; }

    /// <summary>Choose how to handle an invalid extension of a valid short delimiter.</summary>
    public InvalidExtensionPolicy InvalidExtensionPolicy { get; set; }

    /// <summary>Determines how scanner profiles compete for an input frame.</summary>
    public ScannerMatchPolicy ScannerMatchPolicy { get; set; }

    /// <summary>Default gesture strings indexed by stable application shortcut identifiers.</summary>
    public IDictionary<string, string> Shortcuts { get; private set; } = new Dictionary<string, string>(StringComparer.Ordinal);

    internal KeyHandlerOptions Copy()
    {
        var copy = (KeyHandlerOptions)MemberwiseClone();
        copy.Shortcuts = new Dictionary<string, string>(Shortcuts, StringComparer.Ordinal);
        copy.BarcodeProfiles = BarcodeProfiles.Select(profile => profile?.Copy()
            ?? throw new ArgumentException("Barcode profiles cannot contain null entries.")).ToList();
        return copy;
    }

    internal CaptureSettings Snapshot() => new(this);

    /// <summary>Maximum queued events per async registration. Full queues reject the newest event; native input never waits.</summary>
    public int AsyncQueueCapacity { get; set; } = 256;

    /// <summary>Includes key content and native codes in diagnostics. Enable only with explicit user consent.</summary>
    public bool IncludeSensitiveDiagnosticData { get; set; }
    /// <summary>
    /// Gets or sets how built-in <see cref="Handlers.KeySequenceHandler"/> instances
    /// resolve a complete sequence that is also a prefix of a longer sequence.
    /// </summary>
    public Core.Models.SequenceOverlapPolicy SequenceOverlapPolicy { get; set; } =
        Core.Models.SequenceOverlapPolicy.ExecuteImmediately;

    /// <summary>
    /// Gets or sets an optional physical-key translator backed by the active operating-system
    /// keyboard layout. Apple uses this before its US-style HID fallback for printable keys.
    /// </summary>
    public Core.Interfaces.IKeyboardLayoutTranslator? KeyboardLayoutTranslator { get; set; }

    /// <summary>
    /// Gets explicitly configured keyboard-wedge scanner profiles. When empty, the
    /// legacy barcode timeout and length properties define a compatible default profile.
    /// </summary>
    public IList<BarcodeScannerProfile> BarcodeProfiles { get; private set; } = new List<BarcodeScannerProfile>();

    /// <summary>
    /// Gets or sets the legacy default scanner timeout in milliseconds.
    /// Ignored when <see cref="BarcodeProfiles"/> contains profiles.
    /// </summary>
    public int BarcodeTimeout { get; set; } = 100;

    /// <summary>
    /// Gets or sets the legacy default minimum barcode length.
    /// Ignored when <see cref="BarcodeProfiles"/> contains profiles.
    /// </summary>
    public int MinBarcodeLength { get; set; } = 5;

    /// <summary>
    /// Upper bound on the in-progress scan buffer. Guards against an unterminated fast
    /// key stream growing memory without bound on the input thread; when the buffer
    /// reaches this size it is reset. Generous by default so legitimate long payloads
    /// (e.g. 2D/QR codes) are not truncated.
    /// </summary>
    public int MaxBarcodeLength { get; set; } = 4096;

    /// <summary>
    /// When <c>true</c>, KeyHandlerService stops invoking subsequent handlers as
    /// soon as one sets <see cref="Core.Models.KeyEventArgs.Handled"/> to
    /// <c>true</c>. Defaults to <c>false</c> to preserve the historical
    /// fan-out behavior where every registered handler sees every event
    /// regardless of consumption.
    /// </summary>
    public bool StopOnHandled { get; set; }

    /// <summary>
    /// Enables key-release events. Disabled by default to preserve the historical
    /// key-down-only dispatch contract.
    /// </summary>
    public bool CaptureKeyUp { get; set; }

    /// <summary>
    /// Enables native auto-repeat key-down events. Disabled by default so held hotkeys
    /// and scanner input do not fire repeatedly.
    /// </summary>
    public bool AllowKeyRepeat { get; set; }

    /// <summary>
    /// Enables structured native/normalized keyboard diagnostics. Disabled by default
    /// so the input hot path performs no diagnostic string formatting.
    /// </summary>
    public bool EnableDiagnostics { get; set; }

    /// <summary>
    /// Enables low-cardinality <see cref="System.Diagnostics.Metrics"/> counters and
    /// handler-duration measurements. Disabled by default so the input hot path does
    /// not initialize instruments, read a clock, or emit measurements.
    /// </summary>
    public bool EnableMetrics { get; set; }
}
