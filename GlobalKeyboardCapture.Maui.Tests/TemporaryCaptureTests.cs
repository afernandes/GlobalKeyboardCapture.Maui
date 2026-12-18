using System.Diagnostics;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class TemporaryCaptureTests : IDisposable
{
    private readonly FakePlatformKeyHandler _platform = new();
    private readonly KeyHandlerService _service;
    private readonly IDisposable _lease;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public TemporaryCaptureTests()
    {
        _service = new KeyHandlerService(_platform, NullLogger<KeyHandlerService>.Instance);
        _lease = _service.AttachPlatformView(new object());
    }

    [Fact]
    public void TryImport_ConflictAndSwap_PublishesOnlyValidChanges()
    {
        var service = new KeyboardShortcutService(new Dictionary<string, string> { ["a"] = "F2", ["b"] = "F3" });
        var updates = 0;
        service.Changed += (_, _) => updates++;
        var defaults = service.Export();
        service.TryRebind("a", new(KeyboardKey.F3)).Should().BeFalse();
        service.TryImport(new Dictionary<string, string> { ["a"] = "F4", ["unknown"] = "F5" }).Should().BeFalse();
        service.Export().Should().BeEquivalentTo(defaults);
        service.TryImport(new Dictionary<string, string> { ["a"] = "F3", ["b"] = "F2" }).Should().BeTrue();
        service.Export()["b"].Should().Be("F2");
        service.Reset();
        updates.Should().Be(2);
        service.Export().Should().BeEquivalentTo(defaults);
    }

    [Fact]
    public async Task CaptureAsync_ExclusiveAndFiltered_RestoresPreviousRoute()
    {
        var probe = new RecordingKeyHandler();
        using var registration = _service.RegisterHandler(probe);
        var reader = new KeyGestureReader(_service);
        var task = reader.CaptureAsync(new() { Filter = new(42) }, Token);
        _platform.Dispatch(new KeyEventArgs { Device = new(1), Key = KeyboardKey.F2 });
        _platform.Dispatch(new KeyEventArgs { Device = new(42), ControlKey = true });
        task.IsCompleted.Should().BeFalse();
        _platform.Dispatch(new KeyEventArgs { Device = new(42), Key = KeyboardKey.F3, ControlKey = true });
        (await task).Gesture.ToString().Should().Be("Ctrl+F3");
        _platform.Dispatch(new KeyEventArgs { Device = new(42), Key = KeyboardKey.F4 });
        probe.HandledKeys.Select(k => k.Key).Should().Equal(KeyboardKey.F2, KeyboardKey.F4);
    }

    [Fact]
    public async Task CaptureAsync_Interrupted_ReportsEachTerminalState()
    {
        var reader = new KeyGestureReader(_service);
        var task = reader.CaptureAsync(cancellationToken: Token);
        _platform.Dispatch(new KeyEventArgs { Key = KeyboardKey.Escape });
        (await task).Status.Should().Be(GestureCaptureStatus.Canceled);
        (await reader.CaptureAsync(new() { Timeout = TimeSpan.FromMilliseconds(30) }, Token))
            .Status.Should().Be(GestureCaptureStatus.Timeout);
        using var cancel = new CancellationTokenSource();
        var pending = reader.CaptureAsync(cancellationToken: cancel.Token);
        cancel.Cancel();
        (await pending).Status.Should().Be(GestureCaptureStatus.Canceled);
        var last = reader.CaptureAsync(cancellationToken: Token);
        using var pause = _service.SuspendCapture();
        (await last).Status.Should().Be(GestureCaptureStatus.Unavailable);
    }

    private void Send(char? character, int ms, int device = 42) =>
        _platform.Dispatch(new KeyEventArgs
        {
            Device = new(device),
            Key = character is null ? KeyboardKey.Tab : KeyboardKey.None,
            Character = character,
            InputTimestamp = Stopwatch.Frequency + ms * Stopwatch.Frequency / 1000
        });

    [Fact]
    public async Task CalibrateAsync_ConsistentSamples_IncludesTerminatorMarginAndPrefix()
    {
        var task = new ScannerCalibrationService(_service).CalibrateAsync(new() { SampleCount = 2, ExpectedPrefix = "#", Timeout = TimeSpan.FromSeconds(3) }, Token);
        foreach (var start in new[] { 0, 2000 })
        {
            Send('#', start);
            Send('A', start + 10);
            Send('B', start + 30);
            Send(null, start + 120);
        }
        var result = await task;
        result.Status.Should().Be(GestureCaptureStatus.Success);
        result.P95Milliseconds.Should().BeApproximately(20, 0.01);
        result.MeanMilliseconds.Should().BeApproximately(15, 0.01);
        result.MinimumLength.Should().Be(2);
        var profile = result.CreateSuggestedProfile("test");
        profile.Prefix.Should().Be("#");
        profile.InterCharacterTimeout.Should().BeGreaterThan(TimeSpan.FromMilliseconds(90));
        profile.TerminatorKeys.Should().Equal(KeyboardKey.Tab);
        profile.DeviceId.Should().Be(42);
    }

    [Fact]
    public async Task CalibrateAsync_CanceledPartialSample_ReleasesExclusiveRoute()
    {
        using var source = new CancellationTokenSource();
        var handler = new RecordingKeyHandler();
        using var registration = _service.RegisterHandler(handler);
        var pending = new ScannerCalibrationService(_service).CalibrateAsync(cancellationToken: source.Token);
        Send('A', 1);
        source.Cancel();
        (await pending).Status.Should().Be(GestureCaptureStatus.Canceled);
        Send('B', 2);
        handler.HandledKeys.Should().ContainSingle().Which.Character.Should().Be('B');
    }

    [Fact]
    public async Task CalibrateAsync_MixedDevices_RejectsSuggestion()
    {
        var task = new ScannerCalibrationService(_service).CalibrateAsync(new() { Timeout = TimeSpan.FromSeconds(3) }, Token);
        Send('A', 1);
        Send('B', 2, 43);
        var result = await task;
        result.Status.Should().Be(GestureCaptureStatus.InconsistentSamples);
        Action suggest = () => result.CreateSuggestedProfile("test");
        suggest.Should().Throw<InvalidOperationException>();
    }

    public void Dispose()
    {
        _lease.Dispose();
        _service.Dispose();
    }
}
