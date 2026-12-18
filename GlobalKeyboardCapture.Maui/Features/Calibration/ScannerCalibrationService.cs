using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Interfaces;

namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>Measures timing without saving input codes. Uses an exclusive built-in scope.</summary>
/// <param name="service">Application capture service.</param>
public sealed class ScannerCalibrationService(IKeyHandlerService service)
{
    /// <summary>Collects samples from one connection, terminated consistently by Enter or Tab.</summary>
    public Task<ScannerCalibrationResult> CalibrateAsync(ScannerCalibrationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new ScannerCalibrationOptions();
        if (options.MaxDiscardedSamples is < 0 or > 100 || options.SampleCount is < 2 or > 100 || options.MaxGap <= TimeSpan.Zero || options.ExpectedPrefix?.Length > 128)
            throw new ArgumentOutOfRangeException(nameof(options));
        return new ScannerCalibrationSession(options).RunAsync(service, options.Filter, true,
            options.Timeout, options.Concurrency, cancellationToken);
    }
}
