using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class Capture260RegressionTests : IDisposable
{
    private readonly FakePlatformKeyHandler _adapter = new();
    private readonly KeyHandlerService _service;
    private readonly IDisposable _lease;
    private readonly FakeTimeProvider _clock = new();

    public Capture260RegressionTests()
    {
        _service = new(_adapter, NullLogger<KeyHandlerService>.Instance,
            new KeyHandlerOptions { AllowKeyRepeat = true, CaptureKeyUp = true });
        _lease = _service.AttachPlatformView(new object());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Explain_IgnoredEvent_ExcludesRegistration(bool repeat)
    {
        using var handler = new KeySequenceHandler(_clock);
        using var mapping = handler.RegisterSequence(["F1", "F2"], () => { });
        using var registration = _service.RegisterHandler(handler);
        var key = new KeyEventArgs
        {
            Key = KeyboardKey.F1,
            RepeatCount = repeat ? 1 : 0,
            EventType = repeat ? KeyboardEventType.KeyDown : KeyboardEventType.KeyUp
        };
        handler.ShouldHandle(key).Should().BeFalse();
        _service.Explain(new KeyBinding(KeyGesture.Parse("F1")), key).Single()
            .Reason.Should().Be(KeyboardRouteReason.EventExcluded);
    }

    [Fact]
    public void Explain_KeyUpHotkey_ExcludesRegistration()
    {
        var handler = new HotkeyHandler();
        using var mapping = handler.RegisterHotkey("F1", () => { });
        using var registration = _service.RegisterHandler(handler);
        var key = new KeyEventArgs { Key = KeyboardKey.F1, EventType = KeyboardEventType.KeyUp };
        handler.ShouldHandle(key).Should().BeFalse();
        _service.Explain(new KeyBinding(KeyGesture.Parse("F1")), key).Single()
            .Reason.Should().Be(KeyboardRouteReason.EventExcluded);
    }

    [Theory]
    [InlineData("F3", true)]
    [InlineData("F4", false)]
    public void AnalyzeConflicts_SiblingOrSubsequence_RecognizesOnlyStrictPrefix(string third, bool prefix)
    {
        using var handler = new KeySequenceHandler(_clock, SequenceOverlapPolicy.RejectAmbiguous);
        using var first = handler.RegisterSequence(["F1", "F2", "F3"], () => { });
        using var token = _service.RegisterHandler(handler);
        if (prefix)
        {
            Action register = () => handler.RegisterSequence(["F1", "F2"], () => { });
            register.Should().Throw<InvalidOperationException>();
            return;
        }
        using var sibling = handler.RegisterSequence(["F1", "F2", third], () => { });
        _service.FindConflicts(new()).Items.Should().BeEmpty();
        _service.FindConflicts(new() { IncludeSharedPrefixes = true }).Items.Single().Kind.Should().Be(KeyboardConflictKind.SharedPrefix);
        _service.AnalyzeConflicts().Single().Kind.Should().Be(KeyboardConflictKind.SequencePrefix);
    }

    [Fact]
    public void Update_DescriptorCaseOnly_PreservesConnection()
    {
        var devices = new KeyboardDeviceRegistry();
        devices.Update(new(1, descriptor: "KBD"));
        var device = devices.Devices.Single();
        devices.Update(new(1, descriptor: "kbd"));
        var changed = devices.Devices.Single();
        new KeyboardDeviceFilter(descriptor: "KBD").Matches(new() { Device = changed }).Should().BeTrue();
        changed.ConnectionId.Should().Be(device.ConnectionId);
    }

    [Fact]
    public async Task CaptureAsync_TwoLiveDevicesSameDescriptor_RespectsSelectedId()
    {
        var devices = new KeyboardDeviceRegistry();
        _service.ObserveDevices(devices);
        devices.Update(new(1, descriptor: "kbd"));
        devices.Update(new(2, descriptor: "kbd"));
        var task = new KeyGestureReader(_service).CaptureAsync(new()
        {
            Filter = new(1),
            ConnectionPolicy = KeyboardConnectionPolicy.AllowMatchingDescriptor,
            Timeout = TimeSpan.FromSeconds(1)
        }, TestContext.Current.CancellationToken);
        foreach (int id in new[] { 2, 1 })
            _adapter.Dispatch(new()
            {
                Device = devices.Devices.Single(x => x.Id == id),
                Key = id == 2 ? KeyboardKey.F2 : KeyboardKey.F1
            });
        (await task).Gesture.Should().Be(KeyGesture.Parse("F1"));
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(1, 2, false)]
    [InlineData(1, 2, true)]
    public void Validate_DescriptorContinuity_PredictsProfileAcceptance(int oldId, int newId, bool updateProfile)
    {
        static ScannerCalibrationResult Series(int id) => new(GestureCaptureStatus.Success, 3, id,
            KeyboardKey.Enter, 5, 5, 5, 2)
        { Descriptor = "kbd", ConnectionId = id };
        var old = Series(oldId);
        var current = Series(newId);
        old.Validate(current, KeyboardConnectionPolicy.AllowMatchingDescriptor).IsValid.Should().BeTrue();
        var options = new KeyHandlerOptions();
        var profile = old.CreateSuggestedProfile("test");
        if (updateProfile) profile = old.CreateValidatedProfile("test", current, KeyboardConnectionPolicy.AllowMatchingDescriptor);
        options.BarcodeProfiles.Add(profile);
        using var handler = new BarcodeHandler(options, _clock);
        var results = new List<string>();
        handler.BarcodeScanned += (_, value) => results.Add(value);
        var device = new KeyboardDeviceInfo(newId, descriptor: "kbd") { ConnectionId = newId };
        handler.HandleKey(new() { Text = "AB", Device = device });
        handler.HandleKey(new() { Key = KeyboardKey.Enter, Device = device });
        if (oldId != newId && !updateProfile) results.Should().BeEmpty();
        else results.Should().Equal("AB");
    }

    private BarcodeHandler Overlap(int longMin = 2, DuplicateScanPolicy duplicates = DuplicateScanPolicy.Allow, InvalidExtensionPolicy extension = InvalidExtensionPolicy.Consume)
    {
        var options = new KeyHandlerOptions
        {
            InvalidExtensionPolicy = extension,
            ScannerMatchPolicy = ScannerMatchPolicy.LongestMatch,
            DuplicateScanPolicy = duplicates,
            DuplicateScanWindow = TimeSpan.FromMilliseconds(100)
        };
        foreach (string end in new[] { "!", "!XY" })
            options.BarcodeProfiles.Add(new BarcodeScannerProfile(end)
            {
                EndDelimiter = end,
                MinLength = end == "!" ? 2 : longMin,
                InterCharacterTimeout = TimeSpan.FromMilliseconds(200)
            });
        return new BarcodeHandler(options, _clock);
    }

    [Theory]
    [InlineData(2, "CD")]
    [InlineData(3, "XYCD")]
    public void HandleKey_FallbackOnInvalidLonger_ReplaysUnusedSuffix(int min, string expected)
    {
        using var handler = Overlap(min, extension: InvalidExtensionPolicy.Replay);
        var values = new List<string>();
        handler.BarcodeScanned += (_, value) => values.Add(value);
        handler.HandleKey(new() { Text = "AB!XYCD!" });
        _clock.Advance(TimeSpan.FromSeconds(1));
        values.Should().Equal("AB", expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(70)]
    public void HandleKey_FailedLookahead_DoesNotShiftDuplicateWindow(int gap)
    {
        using var handler = Overlap(duplicates: DuplicateScanPolicy.Report);
        var results = new List<string>();
        handler.ScanCompleted += (_, scan) => results.Add(scan.Value + (scan.IsDuplicate ? "*" : ""));
        handler.HandleKey(new() { Text = "XA!" });
        _clock.Advance(TimeSpan.FromMilliseconds(gap));
        handler.HandleKey(new() { Text = "X" });
        _clock.Advance(TimeSpan.FromMilliseconds(120 - gap));
        handler.HandleKey(new() { Text = "A!" });
        _clock.Advance(TimeSpan.FromSeconds(1));
        results.Should().Equal("XA", "XA");
    }

    [Fact]
    public void HandleKey_ReentrantReset_DoesNotPublishStaleReceiving()
    {
        var options = new KeyHandlerOptions();
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("code") { EndDelimiter = "!", MinLength = 2 });
        using var handler = new BarcodeHandler(options, _clock);
        var stages = new List<ScannerStage>();
        handler.ProgressChanged += (_, p) => stages.Add(p.Stage);
        handler.ScanCompleted += (_, _) => handler.ResetInput();
        handler.HandleKey(new() { Text = "AB!C" });
        stages.Should().NotContain(ScannerStage.Receiving);
    }

    [Theory]
    [InlineData(SequenceIsolationMode.PerWindow)]
    [InlineData(SequenceIsolationMode.PerSource)]
    public void HandleKey_DivergenceByAnotherDevice_CancelsByActualPrefixOrigin(SequenceIsolationMode mode)
    {
        var ui = new QueuedKeyboardDispatcher();
        using var handler = new KeySequenceHandler(_clock, SequenceOverlapPolicy.PreferLongest)
        {
            Isolation = mode,
            Execution = new KeyboardActionDispatcher(ui)
        };
        int calls = 0;
        using var shortToken = handler.RegisterSequence(["F1", "F2"], () => calls++);
        using var longToken = handler.RegisterSequence(["F1", "F2", "F3"], () => { });
        using var first = _service.CreateScope(new KeyboardDeviceFilter(1));
        using var second = _service.CreateScope(new KeyboardDeviceFilter(2));
        using var a = first.RegisterHandler(handler);
        using var b = second.RegisterHandler(handler);
        _adapter.Dispatch(new() { Device = new(1), Key = KeyboardKey.F1 });
        _adapter.Dispatch(new() { Device = new(1), Key = KeyboardKey.F2 });
        _adapter.Dispatch(new() { Device = new(2), Key = KeyboardKey.F4 });
        first.IsEnabled = false;
        _clock.Advance(TimeSpan.FromSeconds(2));
        ui.Drain();
        calls.Should().Be(0);
    }

    [Theory]
    [InlineData("\u00a0")]
    [InlineData("Ctrl+\u00a0")]
    [InlineData("Space")]
    public void Serialize_ValidShortcut_RoundTrips(string text)
    {
        var initial = new KeyboardShortcutService(new Dictionary<string, string> { ["action"] = text });
        var profile = initial.ExportProfile("checkout", "Checkout");
        initial.Validate(profile).Success.Should().BeTrue();
        var json = KeyboardShortcutJson.Serialize(profile);
        initial.TryActivateJson(json).Success.Should().BeTrue();
    }

    [Fact]
    public void Explain_UnknownWindow_MatchesNativeDispatch()
    {
        var handler = new HotkeyHandler();
        int calls = 0;
        using var mapping = handler.RegisterHotkey("F1", () => calls++);
        using var registration = _service.RegisterHandler(handler);
        var key = new KeyEventArgs { Key = KeyboardKey.F1, WindowId = long.MaxValue };
        _adapter.Dispatch(key);
        calls.Should().Be(0);
        _service.Explain(new KeyBinding(KeyGesture.Parse("F1")), key).Single()
            .Reason.Should().NotBe(KeyboardRouteReason.Conditional);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CaptureAsync_CanceledBeforeStart_HonorsCancellation(bool strict)
    {
        var result = await new KeyGestureReader(_service).CaptureAsync(new()
        {
            Filter = new(404),
            ConnectionPolicy = strict ? KeyboardConnectionPolicy.RequireSameConnection :
                KeyboardConnectionPolicy.FollowDeviceId
        }, new CancellationToken(true));
        result.Status.Should().Be(GestureCaptureStatus.Canceled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadAsync_RepeatedRead_ReportsDuplicateLikeStream(bool stream)
    {
        var options = new KeyHandlerOptions
        {
            DuplicateScanPolicy = DuplicateScanPolicy.Report,
            DuplicateHistoryLifetime = DuplicateHistoryLifetime.Reader,
            DuplicateScanWindow = TimeSpan.FromSeconds(30)
        };
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("codes") { EndDelimiter = "!", MinLength = 2 });
        var reader = new BarcodeReader(_service, options);
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        source.CancelAfter(TimeSpan.FromSeconds(3));
        await using var all = reader.ReadAllAsync(source.Token).GetAsyncEnumerator(source.Token);
        async Task<BarcodeReadResult> Read()
        {
            if (!stream) return await reader.ReadAsync(TimeSpan.FromSeconds(2), source.Token);
            (await all.MoveNextAsync()).Should().BeTrue();
            return all.Current;
        }
        for (int i = 0; i < 3; i++)
        {
            if (i == 2) reader.ClearDuplicateHistory();
            var pending = Read();
            _adapter.Dispatch(new() { Text = "AB!" });
            var result = await pending;
            result.Status.Should().Be(BarcodeReadStatus.Success);
            result.Scan!.IsDuplicate.Should().Be(i == 1);
        }
    }

    [Fact]
    public void HandleKey_OverlappingSequenceSuffix_PrefersLongest()
    {
        using var handler = new KeySequenceHandler(_clock, SequenceOverlapPolicy.PreferLongest);
        var results = new List<string>();
        using var shortToken = handler.RegisterSequence(["F1", "F2"], () => results.Add("short"));
        using var longToken = handler.RegisterSequence(["F1", "F2", "F1", "F2"], () => results.Add("long"));
        foreach (var key in new[] { KeyboardKey.F1, KeyboardKey.F2, KeyboardKey.F1, KeyboardKey.F2 })
            handler.HandleKey(new() { Key = key });
        _clock.Advance(TimeSpan.FromSeconds(2));
        results.Should().Equal("long");
    }

    [Fact]
    public void HandleKey_EmptyNativeText_SkipsCharacterFallback()
    {
        var options = new KeyHandlerOptions();
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("code") { EndDelimiter = "!", MinLength = 2 });
        using var scanner = new BarcodeHandler(options, _clock);
        var results = new List<string>();
        scanner.BarcodeScanned += (_, text) => results.Add(text);
        scanner.HandleKey(new() { Character = 'X', Text = "" });
        scanner.HandleKey(new() { Text = "AB!" });
        results.Should().Equal("AB");
    }

    [Theory]
    [InlineData(DuplicateScanPolicy.Ignore)]
    [InlineData(DuplicateScanPolicy.Reject)]
    [InlineData(DuplicateScanPolicy.Allow)]
    public void HandleKey_NextPayloadOutsideWindow_PreservesBothScans(DuplicateScanPolicy policy)
    {
        using var handler = Overlap(duplicates: policy);
        var results = new List<string>();
        handler.BarcodeScanned += (_, value) => results.Add(value);
        handler.HandleKey(new() { Text = "XA!" });
        _clock.Advance(TimeSpan.FromMilliseconds(70));
        handler.HandleKey(new() { Text = "X" });
        _clock.Advance(TimeSpan.FromMilliseconds(50));
        handler.HandleKey(new() { Text = "A!" });
        _clock.Advance(TimeSpan.FromSeconds(1));
        results.Should().Equal("XA", "XA");
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void HandleKey_ContinuationInOtherWindow_ChecksOriginalLifetime(bool closeOriginal, bool timer)
    {
        var ui = new QueuedKeyboardDispatcher();
        using var handler = new KeySequenceHandler(_clock, SequenceOverlapPolicy.PreferLongest)
        {
            Isolation = SequenceIsolationMode.PerDevice,
            Execution = new KeyboardActionDispatcher(ui)
        };
        var originalId = KeyboardWindowIdentity.Get(_adapter.AttachedViews.Single());
        var other = new object();
        using var otherLease = _service.AttachPlatformView(other);
        var otherId = KeyboardWindowIdentity.Get(other);
        int calls = 0;
        using var shortToken = handler.RegisterSequence(["F1", "F2"], () => calls++);
        using var longToken = handler.RegisterSequence(["F1", "F2", "F3", "F5"], () => { });
        using var registration = _service.RegisterHandler(handler);
        _adapter.Dispatch(new() { Device = new(1), WindowId = originalId, Key = KeyboardKey.F1 });
        _adapter.Dispatch(new() { Device = new(1), WindowId = originalId, Key = KeyboardKey.F2 });
        _adapter.Dispatch(new() { Device = new(1), WindowId = otherId, Key = timer ? KeyboardKey.F3 : KeyboardKey.F4 });
        (closeOriginal ? _lease : otherLease).Dispose();
        _clock.Advance(TimeSpan.FromSeconds(2));
        ui.Drain();
        calls.Should().Be(closeOriginal ? 0 : 1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void HandleKey_IdenticalDelimiterAndPriority_ReportsOnlyTheWinningOutcome(int order)
    {
        var options = new KeyHandlerOptions();
        var valid = new BarcodeScannerProfile("valid") { EndDelimiter = "!", MinLength = 2 };
        var invalid = new BarcodeScannerProfile("invalid") { EndDelimiter = "!", MinLength = 3 };
        options.BarcodeProfiles.Add(order == 1 ? valid : invalid);
        options.BarcodeProfiles.Add(order == 1 ? invalid : valid);
        using var handler = new BarcodeHandler(options, _clock);
        var results = new List<string>();
        handler.BarcodeScanned += (_, value) => results.Add(value);
        int candidates = 0;
        handler.ScanRejected += (_, _) => candidates++;
        handler.FrameRejected += (_, rejection) => results.Add(rejection.Reason.ToString());
        handler.HandleKey(new() { Text = "AB!" });
        candidates.Should().Be(order == 1 ? 0 : 1);
        results.Should().Equal("AB");
    }

    [Theory]
    [InlineData(DuplicateScanPolicy.Allow, 99)]
    [InlineData(DuplicateScanPolicy.Allow, 100)]
    [InlineData(DuplicateScanPolicy.Allow, 120)]
    [InlineData(DuplicateScanPolicy.Ignore, 99)]
    [InlineData(DuplicateScanPolicy.Ignore, 100)]
    [InlineData(DuplicateScanPolicy.Ignore, 120)]
    [InlineData(DuplicateScanPolicy.Reject, 99)]
    [InlineData(DuplicateScanPolicy.Reject, 100)]
    [InlineData(DuplicateScanPolicy.Reject, 120)]
    [InlineData(DuplicateScanPolicy.Report, 99)]
    [InlineData(DuplicateScanPolicy.Report, 100)]
    [InlineData(DuplicateScanPolicy.Report, 120)]
    public void HandleKey_SpeculativeSuffix_UsesExclusiveDuplicateWindow(DuplicateScanPolicy policy, int gap)
    {
        using var handler = Overlap(duplicates: policy);
        var scans = new List<bool>();
        var errors = new List<ScanRejectionReason>();
        handler.ScanCompleted += (_, scan) => scans.Add(scan.IsDuplicate);
        handler.FrameRejected += (_, error) => errors.Add(error.Reason);
        handler.HandleKey(new() { Text = "XA!" });
        _clock.Advance(TimeSpan.FromMilliseconds(70));
        handler.HandleKey(new() { Text = "X" });
        _clock.Advance(TimeSpan.FromMilliseconds(gap - 70));
        handler.HandleKey(new() { Text = "A!" });
        _clock.Advance(TimeSpan.FromSeconds(1));
        if (gap < 100 && policy is DuplicateScanPolicy.Reject or DuplicateScanPolicy.Ignore)
            scans.Should().Equal(false);
        else
            scans.Should().Equal(false, gap < 100 && policy == DuplicateScanPolicy.Report);
        errors.Count.Should().Be(gap < 100 && policy == DuplicateScanPolicy.Reject ? 1 : 0);
    }

    [Theory]
    [InlineData(InvalidExtensionPolicy.Replay, "XYCD")]
    [InlineData(InvalidExtensionPolicy.Consume, "CD")]
    public void HandleKey_EveryPartition_PreservesExtensionPolicy(InvalidExtensionPolicy policy, string expected)
    {
        const string input = "AB!XYCD!";
        for (int mask = 0; mask < 128; mask++)
        {
            using var handler = Overlap(3, extension: policy);
            var values = new List<string>();
            handler.BarcodeScanned += (_, value) => values.Add(value);
            int start = 0;
            for (int i = 0; i < input.Length; i++)
            {
                if (i < input.Length - 1 && (mask & (1 << i)) == 0) continue;
                handler.HandleKey(new() { Text = input[start..(i + 1)] });
                start = i + 1;
            }
            _clock.Advance(TimeSpan.FromSeconds(1));
            values.Should().Equal("AB", expected);
        }
    }

    [Fact]
    public void GetProgress_FullCapacity_FiltersBySourceAndReportsRejection()
    {
        using var handler = new KeySequenceHandler(_clock) { Isolation = SequenceIsolationMode.PerSource };
        using var sequence = handler.RegisterSequence(["F1", "F2"], static () => { });
        using var registration = _service.RegisterHandler(handler);
        for (int id = 1; id <= 65; id++)
            handler.HandleKey(new() { Key = KeyboardKey.F4, Device = new(id) });
        handler.ActiveSessionCount.Should().Be(0);
        for (int id = 1; id <= 65; id++)
            handler.HandleKey(new() { Key = KeyboardKey.F1, Device = new(id) });
        handler.ActiveSessionCount.Should().Be(64);
        handler.GetProgress(new(2)).Single().DeviceId.Should().Be(2);
        handler.RejectedSessionRequests.Should().Be(1);
        _service.GetDetailedSnapshot().RejectedSequenceSessions.Should().Be(1);
    }

    [Fact]
    public void FindConflicts_LargeCatalog_PagesWithoutLosingCounts()
    {
        using var handler = new KeySequenceHandler(_clock);
        using var registration = _service.RegisterHandler(handler);
        for (int i = 0; i < 500; i++)
            handler.RegisterSequence([KeyGesture.Parse("F1"), new KeyGesture((char)(0x4e00 + i))], static () => { });
        var page = _service.FindConflicts(new() { MaxResults = 20, IncludeSharedPrefixes = true });
        page.Items.Count.Should().Be(20);
        page.IsTruncated.Should().BeTrue();
        page.Counts[KeyboardConflictKind.SharedPrefix].Should().Be(124750);
        _service.FindConflicts(new() { Offset = 124749, IncludeSharedPrefixes = true }).Items.Count.Should().Be(1);
        _service.FindConflicts(new()).TotalCount.Should().Be(0);
        using var other = new KeySequenceHandler(_clock);
        using var duplicate = other.RegisterSequence([KeyGesture.Parse("F1"), new KeyGesture((char)0x4e00)], static () => { });
        using var extra = _service.RegisterHandler(other);
        _service.FindConflicts(new()).Counts[KeyboardConflictKind.IdenticalSequence].Should().Be(1);
        other.ClearSequences();
        _service.FindConflicts(new()).TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task CaptureAsync_AmbiguousReconnect_ReturnsAmbiguousDevice()
    {
        var devices = new KeyboardDeviceRegistry();
        _service.ObserveDevices(devices);
        devices.Update(new(1, descriptor: "kbd"));
        var task = new KeyGestureReader(_service).CaptureAsync(new()
        {
            Filter = new(1),
            ConnectionPolicy = KeyboardConnectionPolicy.AllowMatchingDescriptor,
            Timeout = TimeSpan.FromSeconds(2)
        }, TestContext.Current.CancellationToken);
        devices.Remove(1);
        devices.Update(new(2, descriptor: "kbd"));
        devices.Update(new(3, descriptor: "KBD"));
        _adapter.Dispatch(new() { Device = devices.Devices.First(), Key = KeyboardKey.F2 });
        (await task).Status.Should().Be(GestureCaptureStatus.AmbiguousDevice);
    }

    [Fact]
    public void TryApply_SwapAndStalePreview_ChangesBothOrNeither()
    {
        var service = new KeyboardShortcutService(new Dictionary<string, string> { ["a"] = "F1", ["b"] = "F2" });
        string Json(string a, string b) => KeyboardShortcutJson.Serialize(new KeyboardShortcutProfile("work", "Work",
            new Dictionary<string, string> { ["a"] = a, ["b"] = b }));
        var swap = service.PreviewImport(Json("F2", "F1"));
        service.TryApply(swap).Success.Should().BeTrue();
        var stale = service.PreviewImport(Json("F1", "F2"));
        service.TryRebind("a", KeyGesture.Parse("F3")).Should().BeTrue();
        service.TryApply(stale).Success.Should().BeFalse();
        var invalid = service.PreviewImport(Json("F4", "F4"));
        invalid.Changes.Should().Contain(c => c.Kind == ShortcutChangeKind.Conflict);
        service.TryApply(invalid).Success.Should().BeFalse();
        service.Export()["a"].Should().Be("F3");
        service.Export()["b"].Should().Be("F1");
    }

    [Theory]
    [InlineData("AB!XCD!", "XCD")]
    [InlineData("AB!XYCD!", "XYCD")]
    [InlineData("AB!XYZCD!", "CD")]
    public void HandleKey_ThreeOverlappingDelimiters_ReplaysOnlyUnclaimedText(string input, string tail)
    {
        var options = new KeyHandlerOptions
        {
            ScannerMatchPolicy = ScannerMatchPolicy.LongestMatch,
            InvalidExtensionPolicy = InvalidExtensionPolicy.Replay
        };
        foreach (var end in new[] { "!", "!X", "!XYZ" })
            options.BarcodeProfiles.Add(new BarcodeScannerProfile(end)
            {
                EndDelimiter = end,
                MinLength = end == "!X" ? 3 : 2
            });
        using var handler = new BarcodeHandler(options, _clock);
        var values = new List<string>();
        handler.BarcodeScanned += (_, value) => values.Add(value);
        handler.HandleKey(new() { Text = input });
        _clock.Advance(TimeSpan.FromSeconds(1));
        values.Should().Equal("AB", tail);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadAsync_InterruptedSession_ForgetsDuplicateHistory(bool disconnect)
    {
        var devices = new KeyboardDeviceRegistry();
        _service.ObserveDevices(devices);
        devices.Update(new(1, descriptor: "scanner"));
        var options = new KeyHandlerOptions
        {
            DuplicateHistoryLifetime = DuplicateHistoryLifetime.Reader,
            DuplicateScanPolicy = DuplicateScanPolicy.Report,
            DuplicateScanWindow = TimeSpan.FromSeconds(30)
        };
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("retail") { EndDelimiter = "!", MinLength = 2 });
        var reader = new BarcodeReader(_service, options, devices, filter: new(1));
        Task<BarcodeReadResult> Start() => reader.ReadAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        async Task<bool> Scan()
        {
            var task = Start();
            _adapter.Dispatch(new() { Text = "AB!", Device = devices.Devices.Single() });
            return (await task).Scan!.IsDuplicate;
        }
        (await Scan()).Should().BeFalse();
        (await Scan()).Should().BeTrue();
        var interrupted = Start();
        if (disconnect)
        {
            devices.Remove(1);
            devices.Update(new(1, descriptor: "scanner"));
        }
        else
        {
            using var suspension = _service.SuspendCapture();
        }
        (await interrupted).Status.Should().Be(disconnect ? BarcodeReadStatus.DeviceDisconnected : BarcodeReadStatus.Unavailable);
        (await Scan()).Should().BeFalse();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void HandleKey_MultipleExpiredCandidates_ReportsOneFinalTimeout(int nextDevice)
    {
        using var handler = Overlap();
        int candidates = 0, frames = 0;
        handler.ScanRejected += (_, _) => candidates++;
        handler.FrameRejected += (_, _) => frames++;
        handler.HandleKey(new() { Text = "AB", Device = new(1) });
        _clock.Advance(TimeSpan.FromSeconds(1));
        handler.HandleKey(new() { Text = "CD", Device = new(nextDevice) });
        candidates.Should().Be(2);
        frames.Should().Be(1);
    }

    public void Dispose()
    {
        _lease.Dispose();
        _service.Dispose();
    }
}
