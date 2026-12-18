using System.Diagnostics;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class ScannerCalibrationSession(ScannerCalibrationOptions options) : TemporaryCapture<ScannerCalibrationResult>
{
    private readonly List<double> _intervals = [];
    private (KeyboardPlatform Platform, long Window, int? Id, long Connection)? _origin;
    private KeyboardKey _terminator;
    private int _length;
    private int _minimum = int.MaxValue;
    private int _count;
    private long _last;
    private double _terminatorGap;
    private bool _finished;

    protected override ScannerCalibrationResult End(GestureCaptureStatus reason) => new(reason);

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
        var character = key.Key == KeyboardKey.Space ? ' ' : key.Character ?? (key.Text is { Length: > 0 } text ? text[0] : (char?)null);
        if (!terminator && character is null) return;
        var source = (key.Platform, key.WindowId, key.Device?.Id, key.Device?.ConnectionId ?? 0);
        _origin ??= source;
        if (_origin != source || key.ControlKey || key.AltKey || key.WindowsKey)
        {
            Reject();
            return;
        }

        var timestamp = key.InputTimestamp ?? Stopwatch.GetTimestamp();
        if (_length > 0)
        {
            var elapsed = Stopwatch.GetElapsedTime(_last, timestamp);
            if (elapsed < TimeSpan.Zero || elapsed >= options.MaxGap)
            {
                Reject();
                return;
            }
            if (terminator) _terminatorGap = Math.Max(_terminatorGap, elapsed.TotalMilliseconds);
            else _intervals.Add(elapsed.TotalMilliseconds);
        }
        var prefix = options.ExpectedPrefix ?? string.Empty;
        if (terminator)
        {
            if (_length - prefix.Length < 2 || (_count > 0 && _terminator != key.Key))
            {
                Reject();
                return;
            }
            _terminator = key.Key;
            _minimum = Math.Min(_minimum, _length - prefix.Length);
            _length = 0;
            if (++_count == options.SampleCount)
            {
                _finished = true;
                _ = Task.Run(Finish);
            }
            return;
        }

        if (key.Text is { Length: > 1 } || _length >= 4096 ||
            (_length < prefix.Length && character != prefix[_length]))
        {
            Reject();
            return;
        }
        _length++;
        _last = timestamp;
    }

    private void Reject() => Complete(End(GestureCaptureStatus.InconsistentSamples));

    private void Finish()
    {
        _intervals.Sort();
        if (_intervals[^1] <= 0)
        {
            Reject();
            return;
        }
        var percentile = (int)Math.Ceiling(_intervals.Count * 0.95) - 1;
        Complete(new ScannerCalibrationResult(GestureCaptureStatus.Success, _count, _origin?.Id,
            _terminator, _intervals.Average(), _intervals[percentile], _intervals[^1], _minimum, options.ExpectedPrefix, _terminatorGap));
    }
}
