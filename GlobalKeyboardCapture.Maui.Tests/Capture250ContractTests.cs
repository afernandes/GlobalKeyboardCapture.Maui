using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class Capture250ContractTests : IDisposable
{
    private readonly FakePlatformKeyHandler _platform = new();
    private readonly KeyHandlerService _service;
    private readonly IDisposable _lease;
    public Capture250ContractTests()
    {
        _service = new KeyHandlerService(_platform, NullLogger<KeyHandlerService>.Instance);
        _lease = _service.AttachPlatformView(new object());
    }


    [Theory]
    [InlineData(BarcodeValidation.Ean8, "96385074")]
    [InlineData(BarcodeValidation.UpcA, "036000291452")]
    [InlineData(BarcodeValidation.Ean13, "4006381333931")]
    [InlineData(BarcodeValidation.Gtin14, "10012345000017")]
    public void HandleKey_TransformedTradeNumber_ValidatesEveryPosition(BarcodeValidation format, string number)
    {
        foreach (var mode in new[] { format, BarcodeValidation.Gtin })
        {
            var options = new KeyHandlerOptions();
            var profile = new BarcodeScannerProfile("retail") { Validation = mode, MinLength = 1, EndDelimiter = "!" };
            profile.Transformations.Add(new RemovePrefixTransformation("A"));
            profile.Transformations.Add(new RemovePrefixTransformation("B"));
            profile.Validators.Add(value => value == number);
            options.BarcodeProfiles.Add(profile);
            using var scanner = new BarcodeHandler(options, new FakeTimeProvider());
            profile.Transformations.Clear();
            profile.Validators.Add(_ => false);
            var accepted = new List<BarcodeScanResult>();
            var rejected = new List<ScanRejectionReason>();
            scanner.ScanCompleted += (_, scan) => accepted.Add(scan);
            scanner.ScanRejected += (_, error) => rejected.Add(error.Reason);
            scanner.HandleKey(new() { Text = $"AB{number}!" });
            var scan = accepted.Should().ContainSingle().Subject;
            scan.Value.Should().Be(number);
            scan.RawValue.Should().Be("AB" + number);
            scan.AppliedTransformations.Should().Be(2);
            for (int i = 0; i < number.Length; i++)
            {
                var changed = number.ToCharArray();
                changed[i] = changed[i] == '9' ? '0' : (char)(changed[i] + 1);
                scanner.HandleKey(new() { Text = new string(changed) + "!" });
            }
            scanner.HandleKey(new() { Text = "x" + number[1..] + "!" });
            rejected.Should().HaveCount(number.Length + 1).And.OnlyContain(x => x == ScanRejectionReason.InvalidFormat);
        }
    }

    [Theory]
    [InlineData(DuplicateScanPolicy.Allow, 2, false, 0)]
    [InlineData(DuplicateScanPolicy.Report, 2, true, 0)]
    [InlineData(DuplicateScanPolicy.Ignore, 1, false, 0)]
    [InlineData(DuplicateScanPolicy.Reject, 1, false, 1)]
    public void HandleKey_RepeatedWithinWindow_IsolatesDevicesAndExpires(DuplicateScanPolicy policy, int count, bool duplicate, int errors)
    {
        var options = new KeyHandlerOptions { DuplicateScanPolicy = policy, DuplicateScanWindow = TimeSpan.FromMilliseconds(250) };
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("retail") { MinLength = 2, EndDelimiter = "!" });
        var clock = new FakeTimeProvider();
        using var scanner = new BarcodeHandler(options, clock);
        using var registration = _service.RegisterHandler(scanner);
        var accepted = new List<bool>();
        scanner.ScanCompleted += (_, scan) => accepted.Add(scan.IsDuplicate);
        void Scan(int id) => _platform.Dispatch(new() { Text = "AB!", Device = new(id) });
        Scan(1);
        clock.Advance(TimeSpan.FromMilliseconds(249));
        Scan(1);
        accepted.Should().HaveCount(count);
        accepted.Last().Should().Be(duplicate);
        Scan(2);
        clock.Advance(TimeSpan.FromMilliseconds(250));
        Scan(1);
        accepted.Skip(count).Should().Equal(false, false);
        _service.GetDetailedSnapshot().Rejections[ScanRejectionReason.Duplicate].Should().Be(errors);
        registration.Dispose();
        _service.GetDetailedSnapshot().Interruptions[InputResetReason.Removal].Should().Be(1);
    }

    [Theory]
    [InlineData(SequenceIsolationMode.PerDevice, 2)]
    [InlineData(SequenceIsolationMode.PerSource, 2)]
    [InlineData(SequenceIsolationMode.PerWindow, 1)]
    [InlineData(SequenceIsolationMode.ResetOnSourceChange, 0)]
    public void HandleKey_InterleavedDevices_UsesSelectedIsolation(SequenceIsolationMode isolation, int count)
    {
        using var handler = new KeySequenceHandler(new FakeTimeProvider()) { Isolation = isolation };
        int calls = 0;
        using var registration = handler.RegisterSequence([KeyGesture.Parse("F1"), KeyGesture.Parse("F2")], () => calls++);
        foreach (var key in new[] { KeyboardKey.F1, KeyboardKey.F2 })
            foreach (int id in new[] { 1, 2 })
                handler.HandleKey(new() { Key = key, Device = new(id) });
        calls.Should().Be(count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("""{"schemaVersion":2,"id":"a","name":"b","shortcuts":{}}""")]
    [InlineData("""{"id":"a","name":"b","shortcuts":{"a":"F2","a":"F3"}}""")]
    [InlineData("""{"id":"a","id":"b","name":"b","shortcuts":{}}""")]
    [InlineData("""{"id":"a","name":"b","shortcuts":{"a":1}}""")]
    [InlineData("""{"id":"a","name":"b","shortcuts":{"missing":"F2"}}""")]
    [InlineData("""{"id":"a","name":"b","shortcuts":{"a":"F2"}}""")]
    [InlineData("""{"id":"a","name":"b","shortcuts":{"a":"invalid gesture"}}""")]
    public void TryActivateJson_InvalidProfile_PreservesPreviousBindings(string? json)
    {
        var shortcuts = new KeyboardShortcutService(new Dictionary<string, string> { ["a"] = "F1", ["b"] = "F2" });
        shortcuts.TryActivateJson(json).Success.Should().BeFalse();
        shortcuts.Export()["a"].Should().Be("F1");
    }

    [Fact]
    public void TryActivateJson_UnversionedProfile_ExportsCanonicalVersion()
    {
        var shortcuts = new KeyboardShortcutService(new Dictionary<string, string> { ["a"] = "F1" });
        shortcuts.TryActivateJson("""{"id":"a","name":"b","shortcuts":{"a":"F2"}}""").Success.Should().BeTrue();
        KeyboardShortcutJson.Serialize(shortcuts.ExportProfile("a", "b")).Should()
            .Be("""{"schemaVersion":1,"id":"a","name":"b","shortcuts":{"a":"F2"}}""");
    }

    [Fact]
    public void Explain_MutatingHandler_InvalidatesCachedCandidatesWithoutInvokingCommand()
    {
        var handler = new HotkeyHandler();
        using var token = _service.RegisterHandler(handler);
        var binding = new KeyBinding(KeyGesture.Parse("F1"));
        var origin = new KeyEventArgs { Key = KeyboardKey.F1 };
        _service.FindBindings(binding).Should().BeEmpty();
        int calls = 0;
        using var item = handler.RegisterHotkey("F1", () => calls++);
        _service.FindBindings(binding).Should().ContainSingle();
        _service.Explain(binding, origin).Single().Reason.Should().Be(KeyboardRouteReason.Conditional);
        item.Dispose();
        _service.FindBindings(binding).Should().BeEmpty();
        calls.Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HandleKey_ValidatorFails_ReportsOnceAndAcceptsNextFrame(bool reenter)
    {
        var options = new KeyHandlerOptions();
        var profile = new BarcodeScannerProfile("guard") { MinLength = 2, EndDelimiter = "!" };
        BarcodeHandler? active = null;
        profile.Validators.Add(value =>
        {
            if (value == "OK") return true;
            if (reenter) active!.HandleKey(new() { Text = "OK!" });
            return false;
        });
        options.BarcodeProfiles.Add(profile);
        using var scanner = new BarcodeHandler(options, new FakeTimeProvider());
        active = scanner;
        var rejected = new List<ScanRejectionReason>();
        var scans = new List<string>();
        scanner.ScanRejected += (_, item) => rejected.Add(item.Reason);
        scanner.BarcodeScanned += (_, value) => scans.Add(value);
        scanner.HandleKey(new() { Text = "NO!OK!" });
        rejected.Should().Equal(ScanRejectionReason.ValidationFailed);
        scans.Should().Equal("OK");
    }

    [Fact]
    public async Task CaptureAsync_UnknownStrictDevice_InterruptsBeforeRegistration()
    {
        var reader = new KeyGestureReader(_service);
        var result = await reader.CaptureAsync(new GestureCaptureOptions
        {
            Filter = new(42),
            ConnectionPolicy = KeyboardConnectionPolicy.RequireSameConnection
        }, TestContext.Current.CancellationToken);
        result.Status.Should().Be(GestureCaptureStatus.Interrupted);
        _service.HandlerCount.Should().Be(0);
    }

    [Theory]
    [InlineData("remove")]
    [InlineData("replace")]
    [InlineData("clear")]
    public void RegisterSequence_ChangingIsolatedRegistration_NotifiesPendingProgressReset(string operation)
    {
        using var handler = new KeySequenceHandler(new FakeTimeProvider()) { Isolation = SequenceIsolationMode.PerSource };
        using var registration = handler.RegisterSequence(["F1", "F2"], () => { });
        handler.HandleKey(new() { Key = KeyboardKey.F1, Device = new(1) });
        int changes = 0;
        handler.ProgressChanged += (_, _) => changes++;
        if (operation == "clear") handler.ClearSequences();
        else if (operation == "replace") handler.RegisterSequence(["F1", "F2"], () => { });
        else registration.Dispose();
        changes.Should().Be(1);
        handler.CancelPendingSequences().Should().BeFalse();
    }

    public void Dispose()
    {
        _lease.Dispose();
        _service.Dispose();
    }
}
