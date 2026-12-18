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

public sealed class CaptureRegressionTests : IDisposable
{
    private readonly FakePlatformKeyHandler _platform = new();
    private readonly KeyHandlerService _service;
    private readonly IDisposable _lease;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public CaptureRegressionTests()
    {
        _service = new KeyHandlerService(_platform, NullLogger<KeyHandlerService>.Instance);
        _lease = _service.AttachPlatformView(new object());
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
    public async Task CalibrateAsync_LogicalAndTranslatedDiffer_UsesScannerText()
    {
        var task = new ScannerCalibrationService(_service).CalibrateAsync(new() { SampleCount = 2, ExpectedPrefix = "#", Timeout = TimeSpan.FromSeconds(2) }, Token);
        for (int n = 0; n < 2; n++)
        {
            _platform.Dispatch(new KeyEventArgs { Character = '3', Text = "#", ShiftKey = true, Device = new(42), InputTimestamp = Stopwatch.Frequency + n * Stopwatch.Frequency });
            Send('A', n * 1000 + 10);
            Send('B', n * 1000 + 20);
            Send(null, n * 1000 + 30);
        }
        (await task).Status.Should().Be(GestureCaptureStatus.Success);
    }

    [Fact]
    public void ResetInput_DisjointScopeDisabled_KeepsQueuedHotkey()
    {
        var ui = new QueuedKeyboardDispatcher();
        var hotkeys = new HotkeyHandler { Execution = new KeyboardActionDispatcher(ui) };
        using var a = _service.CreateScope(new KeyboardDeviceFilter(1));
        using var b = _service.CreateScope(new KeyboardDeviceFilter(2));
        using var ra = a.RegisterHandler(hotkeys);
        using var rb = b.RegisterHandler(hotkeys);
        int calls = 0;
        using var binding = hotkeys.RegisterHotkey("F2", () => calls++);
        var key = new KeyEventArgs { Key = KeyboardKey.F2, Device = new(2) };
        _platform.Dispatch(key);
        key.Handled.Should().BeTrue();
        a.IsEnabled = false;
        ui.Drain();
        calls.Should().Be(1);
    }

    [Fact]
    public void RegisterHandler_SecondLeaseDisposed_PreservesFirstOwner()
    {
        var handler = new RecordingKeyHandler();
        using var token = _service.RegisterHandler(handler);
        _service.RegisterHandler(handler).Dispose();
        Send('B', 5);
        handler.HandledKeys.Should().ContainSingle();
    }

    [Fact]
    public void HandleKey_FixedAndDelimited_EmitsOnlyOneScan()
    {
        var opts = new KeyHandlerOptions();
        opts.BarcodeProfiles.Add(new BarcodeScannerProfile("fixed") { MinLength = 3, FixedLength = 3 });
        opts.BarcodeProfiles.Add(new BarcodeScannerProfile("delimited") { MinLength = 3, EndDelimiter = "!" });
        using var handler = new BarcodeHandler(opts);
        var values = new List<string>();
        handler.BarcodeScanned += (_, value) => values.Add(value);
        handler.HandleKey(new KeyEventArgs { Text = "ABC!" });
        values.Should().Equal("ABC");
    }

    [Fact]
    public void RegisterHandler_BatchThenIndividual_DisposesOnlyDuplicate()
    {
        using var scope = _service.CreateScope();
        var handler = new RecordingKeyHandler();
        using var token = scope.RegisterHandlers(batch => batch.Add(handler));
        scope.RegisterHandler(handler).Dispose();
        Send('X', 1);
        handler.HandledKeys.Should().ContainSingle();
    }

    [Fact]
    public async Task ReadAsync_PartialDelimiterWithRejectedSibling_UsesFullFrame()
    {
        var opts = new KeyHandlerOptions();
        opts.BarcodeProfiles.Add(new BarcodeScannerProfile("short") { MinLength = 5, EndDelimiter = "!" });
        opts.BarcodeProfiles.Add(new BarcodeScannerProfile("long") { MinLength = 2, EndDelimiter = "!!" });
        var read = new BarcodeReader(_service, opts).ReadAsync(TimeSpan.FromSeconds(2), Token);
        _platform.Dispatch(new KeyEventArgs { Text = "AB!!" });
        (await read).Status.Should().Be(BarcodeReadStatus.Success);
    }

    [Fact]
    public async Task CalibrateAsync_ModalInterruptsSample_DoesNotJoinSegments()
    {
        var task = new ScannerCalibrationService(_service).CalibrateAsync(new() { SampleCount = 2, Timeout = TimeSpan.FromSeconds(2) }, Token);
        Send('A', 0);
        using (var parent = _service.CreateScope())
        using (var dialog = parent.CreateChildScope("modal", CaptureScopeMode.Exclusive))
            Send('X', 5);
        Send('B', 10);
        Send(null, 20);
        Send('C', 50);
        Send('D', 60);
        Send(null, 70);
        (await task).Status.Should().NotBe(GestureCaptureStatus.Success);
    }

    [Fact]
    public void HandleKey_DispatchRejected_DoesNotSwallowKey()
    {
        var hotkeys = new HotkeyHandler { Execution = new KeyboardActionDispatcher(new IntermittentDispatcher()) };
        var calls = 0;
        using var binding = hotkeys.RegisterHotkey("F2", () => calls++);
        hotkeys.HandleKey(new KeyEventArgs { Key = KeyboardKey.F2 });
        hotkeys.HandleKey(new KeyEventArgs { Key = KeyboardKey.F2 });
        var third = new KeyEventArgs { Key = KeyboardKey.F2 };
        hotkeys.HandleKey(third);
        calls.Should().Be(2);
        third.Handled.Should().BeFalse();
    }

    [Fact]
    public async Task CalibrateAsync_ExcludedPassword_InterruptsPartialSample()
    {
        var platform = new FakePlatformKeyHandler();
        using var owner = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance, new KeyHandlerOptions
        {
            FocusPolicy = KeyboardFocusPolicy.IgnorePasswordInput,
            FocusInterruption = FocusInterruptionPolicy.ResetPartialInput
        });
        using var lease = owner.AttachPlatformView(new object());
        var task = new ScannerCalibrationService(owner).CalibrateAsync(new() { SampleCount = 2, Timeout = TimeSpan.FromSeconds(2) }, Token);
        void Key(char? c, int n, KeyboardFocusKind focus = default) => platform.Dispatch(new KeyEventArgs
        {
            Key = c == null ? KeyboardKey.Enter : KeyboardKey.None,
            Character = c,
            FocusKind = focus,
            Device = new(42),
            InputTimestamp = Stopwatch.Frequency + n * Stopwatch.Frequency / 1000
        });
        Key('A', 0);
        Key('X', 5, KeyboardFocusKind.Password);
        Key('B', 10);
        Key(null, 20);
        Key('C', 50);
        Key('D', 60);
        Key(null, 70);
        (await task).Status.Should().NotBe(GestureCaptureStatus.Success);
    }

    [Fact]
    public void TryActivate_SecondUserPartialProfile_DoesNotInheritFirstUser()
    {
        var catalog = new KeyboardShortcutService(new Dictionary<string, string> { { "a", "F1" }, { "b", "F2" } });
        catalog.TryImport(new Dictionary<string, string> { { "a", "F3" } }).Should().BeTrue();
        catalog.TryActivate(new("second", "User B", new Dictionary<string, string> { { "b", "F4" } })).Success.Should().BeTrue();
        catalog.Export()["a"].Should().Be("F1");
    }

    [Fact]
    public void KeyGesture_PrintableUnicode_RoundTrips()
    {
        var gesture = new KeyGesture('\u00a0', KeyModifiers.Control);
        KeyGesture.TryParse(gesture.ToString(), out var restored).Should().BeTrue();
        restored.Should().Be(gesture);
    }

    [Fact]
    public void HandleKey_FixedAndDelimitedSeparateEvents_ReportsOneFrame()
    {
        var options = new KeyHandlerOptions();
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("fixed") { MinLength = 3, FixedLength = 3, InterCharacterTimeout = TimeSpan.FromSeconds(5) });
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("delimited") { MinLength = 3, EndDelimiter = "!", InterCharacterTimeout = TimeSpan.FromSeconds(5) });
        using var handler = new BarcodeHandler(options);
        var values = new List<string>();
        handler.ScanCompleted += (_, scan) => values.Add(scan.ProfileName + "=" + scan.Value);
        foreach (var c in "ABC!") handler.HandleKey(new KeyEventArgs { Character = c, Device = new(42) });
        values.Should().Equal("fixed=ABC");
    }

    [Fact]
    public void AnalyzeConflicts_DisjointDevices_ReturnsNoEffectiveConflict()
    {
        var h1 = new HotkeyHandler();
        var h2 = new HotkeyHandler();
        using var a = h1.RegisterHotkey("F2", () => { });
        using var b = h2.RegisterHotkey("F2", () => { });
        using var c = _service.RegisterHandler(h1, new KeyboardDeviceFilter(1));
        using var d = _service.RegisterHandler(h2, new KeyboardDeviceFilter(2));
        _service.AnalyzeConflicts().Should().BeEmpty();
        _service.GetBindingConflicts().Should().ContainSingle().Which.Kind.Should().Be(KeyboardConflictKind.Disjoint);
    }

    [Fact]
    public void TryImport_SecondUserStartsFromDefaults_DoesNotInherit()
    {
        var catalog = new KeyboardShortcutService(new Dictionary<string, string> { { "a", "F1" }, { "b", "F2" } });
        catalog.TryImport(new Dictionary<string, string> { { "a", "F3" } }).Should().BeTrue();
        catalog.Reset();
        catalog.TryImport(new Dictionary<string, string> { { "b", "F4" } }).Should().BeTrue();
        catalog.Export()["a"].Should().Be("F1");
    }
    [Theory]
    [InlineData("!")]
    [InlineData("!!")]
    [InlineData("")]
    public void HandleKey_RandomChunkBoundaries_DeliversExactlyOneResultPerFixedFrame(string delimiter)
    {
        var options = new KeyHandlerOptions();
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("fixed") { MinLength = 3, FixedLength = 3 });
        var other = new BarcodeScannerProfile("other") { MinLength = 3 };
        if (delimiter == "!") other.TerminatorCharacters.Add('!');
        else other.EndDelimiter = "!!";
        options.BarcodeProfiles.Add(other);
        using var scanner = new BarcodeHandler(options, new FakeTimeProvider());
        var values = new List<string>();
        scanner.BarcodeScanned += (_, value) => values.Add(value);
        var expected = Enumerable.Range(100, 200).Select(i => i.ToString()).ToArray();
        var stream = string.Join(delimiter, expected) + delimiter;
        var random = new Random(240);
        for (int start = 0; start < stream.Length;)
        {
            var count = Math.Min(random.Next(1, 10), stream.Length - start);
            scanner.HandleKey(new KeyEventArgs { Text = stream.Substring(start, count) });
            start += count;
        }
        values.Should().Equal(expected);
    }

    [Theory]
    [InlineData(ScannerMatchPolicy.FirstValid, "first")]
    [InlineData(ScannerMatchPolicy.HighestPriority, "second")]
    [InlineData(ScannerMatchPolicy.Independent, "first,second")]
    public void HandleKey_SimultaneousCandidates_AppliesPolicy(ScannerMatchPolicy policy, string expected)
    {
        var options = new KeyHandlerOptions { ScannerMatchPolicy = policy };
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("first") { MinLength = 2, EndDelimiter = "!" });
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("second") { MinLength = 2, EndDelimiter = "!", Priority = 10 });
        using var scanner = new BarcodeHandler(options);
        var names = new List<string>();
        scanner.ScanCompleted += (_, scan) => names.Add(scan.ProfileName);
        scanner.HandleKey(new KeyEventArgs { Text = "AB!" });
        names.Should().Equal(expected.Split(','));
    }

    [Fact]
    public void HandleKey_LongestMatch_ResolvesOnExtensionOrDeadline()
    {
        var clock = new FakeTimeProvider();
        var options = new KeyHandlerOptions { ScannerMatchPolicy = ScannerMatchPolicy.LongestMatch };
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("short") { MinLength = 2, EndDelimiter = "!" });
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("long") { MinLength = 2, EndDelimiter = "!!" });
        using var scanner = new BarcodeHandler(options, clock);
        var names = new List<string>();
        scanner.ScanCompleted += (_, scan) => names.Add(scan.ProfileName);
        scanner.HandleKey(new KeyEventArgs { Text = "AB!!CD!" });
        names.Should().Equal("long");
        clock.Advance(TimeSpan.FromSeconds(10));
        names.Should().Equal("long", "short");
        clock.ActiveTimerCount.Should().Be(0);
    }

    [Fact]
    public void GetSnapshot_ScannerProgress_ReportsOneCompletion()
    {
        var options = new KeyHandlerOptions();
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("test") { MinLength = 2, FixedLength = 2 });
        using var scanner = new BarcodeHandler(options);
        using var registration = _service.RegisterHandler(scanner);
        var stages = new List<ScannerStage>();
        scanner.ProgressChanged += (_, value) => stages.Add(value.Stage);
        Send('A', 0);
        Send('B', 10);
        stages.Should().Equal(ScannerStage.Receiving, ScannerStage.Completed);
        _service.GetSnapshot().CompletedScans.Should().Be(1);
        _service.GetSnapshot().LastSuccessfulScanAt.Should().NotBeNull();
    }

    [Fact]
    public async Task CaptureAsync_ConcurrentRequests_EnforcesFilterAndReplacement()
    {
        var reader = new KeyGestureReader(_service);
        var first = reader.CaptureAsync(new() { Filter = new(1) }, Token);
        var second = reader.CaptureAsync(new() { Filter = new(2) }, Token);
        var attempts = Enumerable.Range(0, 16).Select(_ => Task.Run(() =>
            reader.CaptureAsync(new() { Concurrency = TemporaryCapturePolicy.RejectIfBusy }, Token), Token));
        (await Task.WhenAll(attempts)).Should().OnlyContain(r => r.Status == GestureCaptureStatus.Busy);
        _service.GetSnapshot().TemporaryCaptureCount.Should().Be(2);
        var replacement = reader.CaptureAsync(new() { Filter = new(1), Concurrency = TemporaryCapturePolicy.CancelPrevious }, Token);
        (await first).Status.Should().Be(GestureCaptureStatus.Canceled);
        Send('A', 1, 1);
        Send('B', 2, 2);
        (await replacement).Status.Should().Be(GestureCaptureStatus.Success);
        (await second).Status.Should().Be(GestureCaptureStatus.Success);
        _service.GetSnapshot().TemporaryCaptureCount.Should().Be(0);
    }

    [Fact]
    public async Task CalibrateAsync_SourceDisconnected_InterruptsSample()
    {
        var devices = new KeyboardDeviceRegistry();
        _service.ObserveDevices(devices);
        devices.Update(new(42));
        var task = new ScannerCalibrationService(_service).CalibrateAsync(new() { SampleCount = 2, Timeout = TimeSpan.FromSeconds(2) }, Token);
        _platform.Dispatch(new KeyEventArgs { Character = 'A', Device = devices.Devices.Single() });
        devices.Remove(42);
        (await task).Status.Should().Be(GestureCaptureStatus.Interrupted);
    }

    [Fact]
    public async Task CalibrateAsync_InvalidSampleThenValid_ReportsAndValidatesFreshSamples()
    {
        var updates = new List<ScannerCalibrationProgress>();
        var calibration = new ScannerCalibrationService(_service);
        async Task<ScannerCalibrationResult> Collect()
        {
            var task = calibration.CalibrateAsync(new()
            {
                SampleCount = 2,
                MaxDiscardedSamples = 1,
                ExpectedPrefix = "#",
                Timeout = TimeSpan.FromSeconds(2),
                Progress = new InlineProgress<ScannerCalibrationProgress>(updates.Add)
            }, Token);
            Send('X', 0);
            Send(null, 10);
            for (int i = 100; i <= 200; i += 100)
            {
                Send('#', i);
                Send('A', i + 10);
                Send('B', i + 20);
                Send(null, i + 30);
            }
            return await task;
        }

        var original = await Collect();
        original.Status.Should().Be(GestureCaptureStatus.Success);
        updates.Last().Accepted.Should().Be(2);
        original.DiscardedSamples.Should().Be(1);
        original.AcceptsValidation(await Collect()).Should().BeTrue();
    }

    [Fact]
    public void TryActivate_UnsupportedSchema_PreservesActiveMapping()
    {
        var catalog = new KeyboardShortcutService(new Dictionary<string, string> { ["a"] = "F1" });
        var invalid = new KeyboardShortcutProfile("future", "Test", new Dictionary<string, string> { ["a"] = "F2" }, 2);
        catalog.TryActivate(invalid).Success.Should().BeFalse();
        catalog.Export()["a"].Should().Be("F1");
    }

    [Fact]
    public void HandleKey_MultiCharacterExtension_RefreshesDeadlineAfterEachKey()
    {
        var clock = new FakeTimeProvider();
        var options = new KeyHandlerOptions { ScannerMatchPolicy = ScannerMatchPolicy.LongestMatch };
        foreach (var delimiter in new[] { "!", "!!!" })
            options.BarcodeProfiles.Add(new BarcodeScannerProfile(delimiter)
            {
                MinLength = 2,
                EndDelimiter = delimiter,
                InterCharacterTimeout = TimeSpan.FromMilliseconds(100)
            });
        using var scanner = new BarcodeHandler(options, clock);
        var names = new List<string>();
        scanner.ScanCompleted += (_, scan) => names.Add(scan.ProfileName);
        scanner.HandleKey(new KeyEventArgs { Text = "AB!" });
        clock.Advance(TimeSpan.FromMilliseconds(75));
        scanner.HandleKey(new KeyEventArgs { Text = "!" });
        clock.Advance(TimeSpan.FromMilliseconds(75));
        scanner.HandleKey(new KeyEventArgs { Text = "!" });
        names.Should().Equal("!!!");
        clock.ActiveTimerCount.Should().Be(0);
    }

    [Fact]
    public void HandleKey_DispatchThrowsAfterCallback_ConsumesExactlyOnce()
    {
        var hotkeys = new HotkeyHandler { Execution = new KeyboardActionDispatcher(new ThrowAfterDispatch()) };
        var calls = 0;
        using var binding = hotkeys.RegisterHotkey("F2", () => calls++);
        var key = new KeyEventArgs { Key = KeyboardKey.F2 };
        hotkeys.HandleKey(key);
        calls.Should().Be(1);
        key.Handled.Should().BeTrue();
    }

    [Fact]
    public void HandleKey_SequenceDispatcherRejects_PreservesFinalKey()
    {
        var dispatcher = new KeyboardActionDispatcher(new IntermittentDispatcher());
        dispatcher.TryDispatch(() => { }, "First").Should().BeTrue();
        dispatcher.TryDispatch(() => { }, "Second").Should().BeTrue();
        using var sequences = new KeySequenceHandler(new FakeTimeProvider()) { Execution = dispatcher };
        int calls = 0;
        using var registration = sequences.RegisterSequence([KeyGesture.Parse("F1"), KeyGesture.Parse("F2")], () => calls++);
        sequences.HandleKey(new KeyEventArgs { Key = KeyboardKey.F1 });
        var last = new KeyEventArgs { Key = KeyboardKey.F2 };
        sequences.HandleKey(last);
        calls.Should().Be(0);
        last.Handled.Should().BeFalse();
    }

    [Fact]
    public void AnalyzeConflicts_SequencePrefix_InheritsScopeFilter()
    {
        using var scope = _service.CreateScope(new KeyboardDeviceFilter(42));
        using var sequences = new KeySequenceHandler(new FakeTimeProvider());
        var hotkeys = new HotkeyHandler();
        var first = KeyGesture.Parse("Ctrl+K");
        using var sequence = sequences.RegisterSequence([first, KeyGesture.Parse("Ctrl+C")], () => { });
        using var command = hotkeys.RegisterHotkey(first, () => { });
        using var sequenceToken = scope.RegisterHandler(sequences);
        using var commandToken = _service.RegisterHandler(hotkeys);

        _service.AnalyzeConflicts(new KeyEventArgs { Device = new(42) }).Should()
            .ContainSingle().Which.Kind.Should().Be(KeyboardConflictKind.SequencePrefix);
        _service.AnalyzeConflicts(new KeyEventArgs { Device = new(43) }).Should().BeEmpty();
        _service.FindBindings(new KeyBinding(first), new KeyboardDeviceFilter(43)).Should()
            .ContainSingle().Which.Sequence.Should().BeNull();
    }

    [Fact]
    public async Task TryActivate_ParallelProfileChanges_ExportsOnlyCompleteMappings()
    {
        var defaults = new Dictionary<string, string> { ["a"] = "F1", ["b"] = "F2" };
        var swapped = new Dictionary<string, string> { ["a"] = "F2", ["b"] = "F1" };
        var catalog = new KeyboardShortcutService(defaults);
        var writers = Enumerable.Range(0, 4).Select(index => Task.Run(() =>
        {
            var mappings = index % 2 == 0 ? defaults : swapped;
            for (var attempt = 0; attempt < 100; attempt++)
            {
                catalog.TryActivate(new("test", "Test", mappings)).Success.Should().BeTrue();
                var snapshot = catalog.Export();
                (snapshot["a"], snapshot["b"]).Should().BeOneOf(("F1", "F2"), ("F2", "F1"));
            }
        }, Token));
        await Task.WhenAll(writers);
    }

    [Fact]
    public void ResetInput_OriginScopeDisabled_DiscardsQueuedHotkey()
    {
        var ui = new QueuedKeyboardDispatcher();
        var hotkeys = new HotkeyHandler { Execution = new KeyboardActionDispatcher(ui) };
        using var scope = _service.CreateScope(new KeyboardDeviceFilter(42));
        using var registration = scope.RegisterHandler(hotkeys);
        var calls = 0;
        using var command = hotkeys.RegisterHotkey("F2", () => calls++);
        _platform.Dispatch(new KeyEventArgs { Key = KeyboardKey.F2, Device = new(42) });
        scope.IsEnabled = false;
        scope.IsEnabled = true;
        ui.Drain();
        calls.Should().Be(0);
    }

    public void Dispose()
    {
        _lease.Dispose();
        _service.Dispose();
    }
}
