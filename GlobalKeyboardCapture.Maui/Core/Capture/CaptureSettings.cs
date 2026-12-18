using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Configuration;

internal sealed class CaptureSettings
{
    internal CaptureSettings(KeyHandlerOptions options)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.AsyncQueueCapacity);
        if (!Enum.IsDefined(options.FocusPolicy)) throw new ArgumentOutOfRangeException(nameof(options.FocusPolicy));
        if (!Enum.IsDefined(options.FocusInterruption)) throw new ArgumentOutOfRangeException(nameof(options.FocusInterruption));
        if (!Enum.IsDefined(options.SequenceOverlapPolicy)) throw new ArgumentOutOfRangeException(nameof(options.SequenceOverlapPolicy));

        if (!Enum.IsDefined(options.ScopeInterruption)) throw new ArgumentOutOfRangeException(nameof(options.ScopeInterruption));
        ScopeInterruption = options.ScopeInterruption;
        FocusPolicy = options.FocusPolicy;
        FocusInterruption = options.FocusInterruption;
        AsyncQueueCapacity = options.AsyncQueueCapacity;
        EnableMetrics = options.EnableMetrics;
        EnableDiagnostics = options.EnableDiagnostics;
        IncludeSensitiveDiagnosticData = options.IncludeSensitiveDiagnosticData;
        StopOnHandled = options.StopOnHandled;
        CaptureKeyUp = options.CaptureKeyUp;
        AllowKeyRepeat = options.AllowKeyRepeat;
        KeyboardLayoutTranslator = options.KeyboardLayoutTranslator;
        if (!Enum.IsDefined(options.SequenceIsolation)) throw new ArgumentOutOfRangeException(nameof(options.SequenceIsolation));
        SequenceIsolation = options.SequenceIsolation;
        SequenceOverlapPolicy = options.SequenceOverlapPolicy;
    }

    internal ScopeInterruptionPolicy ScopeInterruption { get; }
    internal bool ExcludesFocus(KeyEventArgs key) =>
        (FocusPolicy == KeyboardFocusPolicy.IgnoreTextInput && key.FocusKind is KeyboardFocusKind.Text or KeyboardFocusKind.Password)
        || (FocusPolicy == KeyboardFocusPolicy.IgnorePasswordInput && key.FocusKind == KeyboardFocusKind.Password);

    internal KeyboardFocusPolicy FocusPolicy { get; }
    internal FocusInterruptionPolicy FocusInterruption { get; }
    internal int AsyncQueueCapacity { get; }
    internal bool EnableMetrics { get; }
    internal bool EnableDiagnostics { get; }
    internal bool IncludeSensitiveDiagnosticData { get; }
    internal bool StopOnHandled { get; }
    internal bool CaptureKeyUp { get; }
    internal bool AllowKeyRepeat { get; }
    internal IKeyboardLayoutTranslator? KeyboardLayoutTranslator { get; }
    internal SequenceIsolationMode SequenceIsolation { get; }
    internal SequenceOverlapPolicy SequenceOverlapPolicy { get; }
}
