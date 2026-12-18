using System.Diagnostics;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class ScannerCalibrationSession(ScannerCalibrationOptions options) : TemporaryCapture<ScannerCalibrationResult>
{
    private readonly List<double> _intervals = [];
    private KeyboardSourceId? _origin;
    private KeyboardDeviceInfo? _device;

    protected override bool Affected(KeyboardInputContext context) =>
        _origin is { } origin && context.Matches(new KeyEventArgs
        {
            Device = _device,
            Platform = origin.Platform,
            WindowId = origin.Window
        });

    private KeyboardKey _terminator;
    private int _length;
    private int _minimum = int.MaxValue;
    private int _count;
    private int _maximum;
    private int _discarded;
    private int _sampleStart;
    private bool _skip;
    private long _last;
    private long _first;
    private TimeSpan _worstMean;
    private double _terminatorGap;
    private bool _finished;

    protected override ScannerCalibrationResult End(GestureCaptureStatus reason) =>
        new(reason, _count) { DiscardedSamples = _discarded };

    protected override void Observe(KeyEventArgs key)
    {
        if (_finished) return;
        if (key.FocusKind == KeyboardFocusKind.Password)
        {
            Complete(End(GestureCaptureStatus.Canceled));
            return;
        }
        key.Handled = true;
        if (key.Key == KeyboardKey.Escape)
        {
            Complete(End(GestureCaptureStatus.Canceled));
            return;
        }
        var terminator = key.Key is KeyboardKey.Enter or KeyboardKey.Tab;
        if (_skip)
        {
            if (terminator) _skip = false;
            return;
        }
        var character = KeyboardTextResolver.First(key);
        if (!terminator && character is null) return;
        var source = KeyboardSourceId.From(key);
        _origin ??= source;
        _device ??= key.Device;
        if (_origin != source || key.ControlKey || key.AltKey || key.WindowsKey)
        {
            Reject("Source or modifiers changed", terminator, true);
            return;
        }

        var timestamp = key.InputTimestamp ?? Stopwatch.GetTimestamp();
        if (_length > 0)
        {
            var elapsed = Stopwatch.GetElapsedTime(_last, timestamp);
            if (elapsed < TimeSpan.Zero || elapsed >= options.MaxGap)
            {
                Reject("Invalid timing", terminator);
                return;
            }
            if (!terminator) _intervals.Add(elapsed.TotalMilliseconds);
        }
        var prefix = options.ExpectedPrefix ?? string.Empty;
        if (terminator)
        {
            if (_length - prefix.Length < 2 || (_count > 0 && _terminator != key.Key))
            {
                Reject("Inconsistent length or terminator", true);
                return;
            }
            _terminatorGap = Math.Max(_terminatorGap, Stopwatch.GetElapsedTime(_last, timestamp).TotalMilliseconds);
            var mean = ScannerTimingPolicy.Average(Stopwatch.GetElapsedTime(_first, _last), _length);
            if (mean > _worstMean) _worstMean = mean;
            _maximum = Math.Max(_maximum, _length - prefix.Length);
            _terminator = key.Key;
            _minimum = Math.Min(_minimum, _length - prefix.Length);
            _length = 0;
            _sampleStart = _intervals.Count;
            _count++;
            _finished = _count == options.SampleCount;
            Report(null);
            if (_finished)
            {
                _ = Task.Run(Finish);
            }
            return;
        }

        if (key.Text is { Length: > 1 } || _length >= 4096 ||
            (_length < prefix.Length && character != prefix[_length]))
        {
            Reject("Invalid prefix, length or text", false);
            return;
        }
        if (_length == 0) _first = timestamp;
        _length++;
        _last = timestamp;
    }

    private void Reject(string reason, bool ended, bool fatal = false)
    {
        _discarded++;
        _intervals.RemoveRange(_sampleStart, _intervals.Count - _sampleStart);
        _length = 0;
        _skip = !ended;
        Report(reason);
        if (fatal || _discarded > options.MaxDiscardedSamples)
            Complete(End(GestureCaptureStatus.InconsistentSamples));
    }

    private void Report(string? reason)
    {
        try { options.Progress?.Report(new(_count, options.SampleCount, _discarded, reason)); }
        catch (Exception error) { System.Diagnostics.Debug.WriteLine(error.GetType().Name); }
    }

    private void Finish()
    {
        _intervals.Sort();
        if (_intervals[^1] <= 0)
        {
            Complete(End(GestureCaptureStatus.InconsistentSamples));
            return;
        }
        var percentile = (int)Math.Ceiling(_intervals.Count * 0.95) - 1;
        Complete(new ScannerCalibrationResult(GestureCaptureStatus.Success, _count, _origin?.Id,
            _terminator, _intervals.Average(), _intervals[percentile], _intervals[^1], _minimum, options.ExpectedPrefix, _terminatorGap)
        {
            MaximumLength = _maximum,
            ConnectionId = _device?.ConnectionId ?? 0,
            Descriptor = _device?.Descriptor,
            MaximumAverage = _worstMean,
            DiscardedSamples = _discarded,
            MedianMilliseconds = (_intervals[(_intervals.Count - 1) / 2] + _intervals[_intervals.Count / 2]) / 2,
            P99Milliseconds = _intervals[(int)Math.Ceiling(_intervals.Count * 0.99) - 1],
            MinimumMilliseconds = _intervals[0]
        });
    }
}
