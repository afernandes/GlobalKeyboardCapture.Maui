using System.Diagnostics;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class Capture250RegressionTests : IDisposable
{
    private readonly FakePlatformKeyHandler _platform = new();
    private readonly KeyHandlerService _service;
    private readonly IDisposable _lease;
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    public Capture250RegressionTests()
    {
        _service = new KeyHandlerService(_platform, NullLogger<KeyHandlerService>.Instance);
        _lease = _service.AttachPlatformView(new object());
    }

    private static BarcodeHandler Scanner(FakeTimeProvider time, string longer = "!!")
    {
        var o = new KeyHandlerOptions { ScannerMatchPolicy = ScannerMatchPolicy.LongestMatch };
        foreach (var d in new[] { "!", longer })
            o.BarcodeProfiles.Add(new BarcodeScannerProfile(d) { MinLength = 2, EndDelimiter = d });
        return new(o, time);
    }

    [Fact]
    public void HandleKey_NextPayloadDoesNotCompleteFrame_LeavesKeyUnhandled()
    {
        using var scanner = Scanner(new FakeTimeProvider());
        scanner.HandleKey(new KeyEventArgs { Text = "AB!" });
        var next = new KeyEventArgs { Text = "C" };
        scanner.HandleKey(next);
        next.Handled.Should().BeFalse();
    }

    [Fact]
    public void HandleKey_ExtensionFails_ReplaysSpeculativePayload()
    {
        var clock = new FakeTimeProvider();
        using var scanner = Scanner(clock, "!XY");
        var values = new List<string>();
        scanner.BarcodeScanned += (_, v) => values.Add(v);
        scanner.HandleKey(new KeyEventArgs { Text = "AB!XZ!" });
        clock.Advance(TimeSpan.FromSeconds(1));
        values.Should().Equal("AB", "XZ");
    }

    [Fact]
    public void HandleKey_FixedWithTrailingDelimiter_NoPhantomProgress()
    {
        var o = new KeyHandlerOptions();
        o.BarcodeProfiles.Add(new BarcodeScannerProfile("fixed") { MinLength = 3, FixedLength = 3 });
        o.BarcodeProfiles.Add(new BarcodeScannerProfile("delim") { MinLength = 3, EndDelimiter = "!" });
        using var scanner = new BarcodeHandler(o);
        var states = new List<ScannerStage>();
        scanner.ProgressChanged += (_, p) => states.Add(p.Stage);
        scanner.HandleKey(new KeyEventArgs { Text = "ABC" });
        states.Should().Equal(ScannerStage.Completed);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public void HandleKey_ScopeChangedAfterDifferentSource_CancelsOnlyMatching(int disabled, int expected)
    {
        var ui = new QueuedKeyboardDispatcher();
        using var handler = new KeySequenceHandler(new FakeTimeProvider()) { Execution = new KeyboardActionDispatcher(ui) };
        int calls = 0;
        using var sequence = handler.RegisterSequence([KeyGesture.Parse("F1"), KeyGesture.Parse("F2")], () => calls++);
        using var a = _service.CreateScope(new KeyboardDeviceFilter(1));
        using var b = _service.CreateScope(new KeyboardDeviceFilter(2));
        using var first = a.RegisterHandler(handler);
        using var second = b.RegisterHandler(handler);
        _platform.Dispatch(new KeyEventArgs { Device = new(1), Key = KeyboardKey.F1 });
        _platform.Dispatch(new KeyEventArgs { Device = new(1), Key = KeyboardKey.F2 });
        _platform.Dispatch(new KeyEventArgs { Device = new(2), Key = KeyboardKey.F1 });
        (disabled == 1 ? a : b).IsEnabled = false;
        ui.Drain();
        calls.Should().Be(expected);
    }

    private void Send(char? c, int ms, long id)
    {
        _platform.Dispatch(new KeyEventArgs
        {
            Device = new(42) { ConnectionId = id },
            Key = c is null ? KeyboardKey.Tab : KeyboardKey.None,
            Character = c,
            InputTimestamp = Stopwatch.Frequency + ms * Stopwatch.Frequency / 1000
        });
    }
    private async Task<ScannerCalibrationResult> Collect(long id, int gap1 = 10, int gap2 = 10)
    {
        var task = new ScannerCalibrationService(_service).CalibrateAsync(new() { SampleCount = 2, Timeout = TimeSpan.FromSeconds(1) }, Token);
        foreach (int t in new[] { 0, 200 })
        {
            Send('A', t, id);
            Send('B', t + gap1, id);
            Send('C', t + gap1 + gap2, id);
            Send(null, t + gap1 + gap2 + 5, id);
        }
        var r = await task;
        r.Status.Should().Be(GestureCaptureStatus.Success);
        return r;
    }

    [Fact]
    public async Task AcceptsValidation_SameObject_Rejects()
    {
        var result = await Collect(1);
        result.AcceptsValidation(result).Should().BeFalse();
        result.Validate(result).FailureReason.Should().Be(ScannerValidationFailure.SameCalibrationSession);
    }

    [Fact]
    public async Task AcceptsValidation_SameIdNewConnection_Rejects()
    {
        var result = await Collect(1);
        var second = await Collect(2);
        result.AcceptsValidation(second).Should().BeFalse();
        result.Validate(second).FailureReason.Should().Be(ScannerValidationFailure.DifferentConnection);
        result.Validate(second, KeyboardConnectionPolicy.FollowDeviceId).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task AcceptsValidation_AverageWithinProfile_MatchesRecognizer()
    {
        var r = await Collect(1);
        var other = await Collect(1, 14, 6);
        var o = new KeyHandlerOptions();
        o.BarcodeProfiles.Add(r.CreateSuggestedProfile("test"));
        using var scanner = new BarcodeHandler(o);
        using var reg = _service.RegisterHandler(scanner);
        int calls = 0;
        scanner.ScanCompleted += (_, s) => calls++;
        Send('A', 0, 1);
        Send('B', 14, 1);
        Send('C', 20, 1);
        Send(null, 25, 1);
        calls.Should().Be(1);
        r.AcceptsValidation(other).Should().BeTrue();
    }

    [Fact]
    public void HandleKey_ReentrantInput_PreservesFrameOrder()
    {
        var o = new KeyHandlerOptions();
        o.BarcodeProfiles.Add(new BarcodeScannerProfile("test") { MinLength = 2, EndDelimiter = "!" });
        using var scanner = new BarcodeHandler(o);
        var values = new List<string>();
        scanner.BarcodeScanned += (_, value) =>
        {
            values.Add(value);
            if (value == "AB") scanner.HandleKey(new KeyEventArgs { Text = "EF!" });
        };
        scanner.HandleKey(new KeyEventArgs { Text = "AB!CD!" });
        values.Should().Equal("AB", "CD", "EF");
    }

    [Fact]
    public void HandleKey_OnlyDeviceNameChanged_PreservesPayload()
    {
        var o = new KeyHandlerOptions();
        o.BarcodeProfiles.Add(new BarcodeScannerProfile("test") { MinLength = 2, EndDelimiter = "!" });
        using var scanner = new BarcodeHandler(o, new FakeTimeProvider());
        var values = new List<string>();
        scanner.BarcodeScanned += (_, v) => values.Add(v);
        scanner.HandleKey(new KeyEventArgs { Text = "AB", Device = new(42, "old") { ConnectionId = 1 } });
        scanner.HandleKey(new KeyEventArgs { Text = "CD!", Device = new(42, "new") { ConnectionId = 1 } });
        values.Should().Equal("ABCD");
    }

    [Fact]
    public void AnalyzeConflicts_BubbleChildWins_ReflectsExecution()
    {
        var platform = new FakePlatformKeyHandler();
        using var owner = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance, new KeyHandlerOptions { StopOnHandled = true });
        using var lease = owner.AttachPlatformView(new object());
        using var parent = owner.CreateScope("parent");
        using var child = parent.CreateChildScope("child", CaptureScopeMode.Bubble);
        var a = new HotkeyHandler();
        var b = new HotkeyHandler();
        var called = new List<string>();
        using var aa = a.RegisterHotkey("F2", () => called.Add("parent"));
        using var bb = b.RegisterHotkey("F2", () => called.Add("child"));
        using var ra = parent.RegisterHandler(a, 100);
        using var rb = child.RegisterHandler(b, 1);
        var key = new KeyEventArgs { Key = KeyboardKey.F2 };
        var conflict = owner.AnalyzeConflicts(key).Single();
        platform.Dispatch(key);
        called.Should().Equal("child");
        conflict.Kind.Should().NotBe(KeyboardConflictKind.Shadowed, "the higher priority parent runs last");
    }

    [Fact]
    public void AnalyzeConflicts_CaseInsensitiveDescriptor_ReportsExact()
    {
        var a = new HotkeyHandler();
        var b = new HotkeyHandler();
        using var aa = a.RegisterHotkey("F2", () => { });
        using var bb = b.RegisterHotkey("F2", () => { });
        using var ra = _service.RegisterHandler(a, new KeyboardDeviceFilter(descriptor: "KBD"));
        using var rb = _service.RegisterHandler(b, new KeyboardDeviceFilter(descriptor: "kbd"));
        _service.AnalyzeConflicts().Single().Kind.Should().Be(KeyboardConflictKind.Exact);
    }

    [Fact]
    public async Task CaptureAsync_SelectedDeviceRemoved_Interrupts()
    {
        var devices = new KeyboardDeviceRegistry();
        _service.ObserveDevices(devices);
        devices.Update(new(42));
        var capture = new KeyGestureReader(_service).CaptureAsync(new() { Filter = new(42), ConnectionPolicy = KeyboardConnectionPolicy.RequireSameConnection, Timeout = TimeSpan.FromMilliseconds(500) }, Token);
        devices.Remove(42);
        devices.Update(new(42));
        _platform.Dispatch(new KeyEventArgs { Device = devices.Devices.Single(), Key = KeyboardKey.F2 });
        (await capture).Status.Should().Be(GestureCaptureStatus.Interrupted);
    }

    [Fact]
    public void HandleKey_PartialDelimiterFailsLonger_PreservesFirstChar()
    {
        var clock = new FakeTimeProvider();
        using var scanner = Scanner(clock, "!XY");
        var values = new List<string>();
        scanner.BarcodeScanned += (_, v) => values.Add(v);
        scanner.HandleKey(new KeyEventArgs { Text = "AB!XCD!" });
        clock.Advance(TimeSpan.FromSeconds(1));
        values.Should().Equal("AB", "XCD");
    }

    [Fact]
    public void HandleKey_SingleProfile_HandlesFullCode()
    {
        var o = new KeyHandlerOptions();
        o.BarcodeProfiles.Add(new BarcodeScannerProfile("test") { MinLength = 2, EndDelimiter = "!" });
        using var scanner = new BarcodeHandler(o, new FakeTimeProvider());
        var values = new List<string>();
        scanner.BarcodeScanned += (_, v) => values.Add(v);
        scanner.HandleKey(new KeyEventArgs { Text = "AB!XZ!" });
        values.Should().Equal("AB", "XZ");
    }

    [Fact]
    public void HandleKey_LongestComplete_HandlesFullCode()
    {
        var clock = new FakeTimeProvider();
        using var scanner = Scanner(clock, "!XY");
        var values = new List<string>();
        scanner.BarcodeScanned += (_, v) => values.Add(v);
        scanner.HandleKey(new KeyEventArgs { Text = "AB!XYCD!" });
        clock.Advance(TimeSpan.FromSeconds(1));
        values.Should().Equal("AB", "CD");
    }

    [Fact]
    public void HandleKey_OverlappingTerminators_AllInputPartitionsPreserveFrames()
    {
        const string text = "AB!XCD!XYEF!";
        for (int mask = 0; mask < 1 << (text.Length - 1); mask++)
        {
            var clock = new FakeTimeProvider();
            using var scanner = Scanner(clock, "!XY");
            var values = new List<string>();
            scanner.BarcodeScanned += (_, value) => values.Add(value);
            int start = 0;
            for (int end = 1; end <= text.Length; end++)
            {
                if (end < text.Length && (mask & (1 << (end - 1))) == 0) continue;
                scanner.HandleKey(new() { Text = text[start..end] });
                start = end;
            }
            clock.Advance(TimeSpan.FromSeconds(1));
            values.Should().Equal("AB", "XCD", "EF");
        }
    }

    [Theory]
    [InlineData(15, 5, ScannerValidationFailure.InterCharacterTimeoutExceeded)]
    [InlineData(13, 13, ScannerValidationFailure.AverageDelayExceeded)]
    [InlineData(12, 12, ScannerValidationFailure.None)]
    public async Task Validate_IndependentTimingLimits_ReportsExactReason(int first, int second, ScannerValidationFailure expected)
    {
        var original = await Collect(1);
        var result = original.Validate(await Collect(1, first, second));
        result.FailureReason.Should().Be(expected);
        result.SampleCount.Should().Be(2);
        result.ObservedAverage.Should().Be((first + second) / 2d);
    }

    public void Dispose()
    {
        _lease.Dispose();
        _service.Dispose();
    }
}
