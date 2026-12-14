using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class CaptureStabilizationTests
{
    [Fact]
    public void HandleKey_DelimiterFallback_UsesOriginalTime()
    {
        var clock = new FakeTimeProvider();
        var options = new KeyHandlerOptions();
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("test")
        {
            EndDelimiter = "XYZ",
            MinLength = 3,
            MaxAverageInterCharacterDelay = TimeSpan.FromMilliseconds(10)
        });
        using var reader = new BarcodeHandler(options, clock);
        var scans = new List<string>();
        ScanRejectionReason? rejection = null;
        reader.ScanRejected += (_, result) => rejection = result.Reason;
        reader.ScanCompleted += (_, result) => scans.Add($"{result.Value} {result.Duration.TotalMilliseconds}ms");
        reader.HandleKey(new KeyEventArgs { Character = 'X' });
        clock.Advance(TimeSpan.FromMilliseconds(60));
        reader.HandleKey(new KeyEventArgs { Character = 'Y' });
        clock.Advance(TimeSpan.FromMilliseconds(1));
        reader.HandleKey(new KeyEventArgs { Text = "AXYZ" });
        scans.Should().BeEmpty();
        rejection.Should().Be(ScanRejectionReason.TypingTooSlow);
    }

    [Fact]
    public void HandleKey_ExcludedFocus_BreaksSequence()
    {
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance,
            new KeyHandlerOptions { FocusPolicy = KeyboardFocusPolicy.IgnorePasswordInput, FocusInterruption = FocusInterruptionPolicy.ResetPartialInput });
        using var lease = service.AttachPlatformView(new object());
        using var handler = new KeySequenceHandler(new FakeTimeProvider());
        var calls = 0;
        handler.RegisterSequence(["A", "B"], () => calls++);
        service.RegisterHandler(handler);
        platform.Dispatch(new KeyEventArgs { Character = 'A' });
        platform.Dispatch(new KeyEventArgs { Character = 'X', FocusKind = KeyboardFocusKind.Password });
        platform.Dispatch(new KeyEventArgs { Character = 'B' });
        calls.Should().Be(0);
    }

    [Fact]
    public void Dispose_LastLease_CancelsPendingAction()
    {
        var time = new FakeTimeProvider();
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance);
        var lease = service.AttachPlatformView(new object());
        using var handler = new KeySequenceHandler(time, SequenceOverlapPolicy.PreferLongest);
        var calls = 0;
        handler.RegisterSequence(["A", "B"], () => calls++);
        handler.RegisterSequence(["A", "B", "C"], () => calls++);
        service.RegisterHandler(handler);
        foreach (var c in "AB") platform.Dispatch(new KeyEventArgs { Character = c });
        lease.Dispose();
        service.IsCapturing.Should().BeFalse();
        time.Advance(TimeSpan.FromSeconds(2));
        calls.Should().Be(0);
    }

    [Fact]
    public void HandleKey_PreferLongestRepeatedSuffix_RecognizesBoth()
    {
        using var handler = new KeySequenceHandler(new FakeTimeProvider(), SequenceOverlapPolicy.PreferLongest);
        var calls = 0;
        handler.RegisterSequence(["A", "B", "A"], () => calls++);
        foreach (var c in "ABABA") handler.HandleKey(new KeyEventArgs { Character = c });
        calls.Should().Be(2);
    }

    [Fact]
    public void Parse_NonBreakingSpace_RoundTrips()
    {
        var gesture = new KeyGesture('\u00A0', KeyModifiers.Control);
        KeyGesture.Parse(gesture.ToString()).Should().Be(gesture);
    }

    [Theory]
    [InlineData(KeyboardConcurrencyPolicy.Queue)]
    [InlineData(KeyboardConcurrencyPolicy.KeepLatest)]
    public async Task HandleKey_DispatcherRecovers_RunsNextRequest(KeyboardConcurrencyPolicy policy)
    {
        var dispatcher = new IntermittentDispatcher();
        var handler = new HotkeyHandler { Execution = new KeyboardActionDispatcher(dispatcher) };
        var failure = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        handler.Execution.Failed += (_, _) => failure.TrySetResult();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        using var token = handler.RegisterHotkeyAsync("A", _ =>
        {
            calls++;
            return gate.Task;
        }, policy);
        handler.HandleKey(new KeyEventArgs { Character = 'A' });
        handler.HandleKey(new KeyEventArgs { Character = 'A' });
        gate.SetResult();
        await failure.Task.WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
        handler.HandleKey(new KeyEventArgs { Character = 'A' });
        calls.Should().Be(2);
    }

    [Fact]
    public void RegisterHandler_EquivalentDescriptors_DeliversOnce()
    {
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance);
        using var lease = service.AttachPlatformView(new object());
        var handler = new KeyboardRecorder();
        service.RegisterHandler(handler, new KeyboardDeviceFilter(descriptor: "ABC"));
        service.RegisterHandler(handler, new KeyboardDeviceFilter(descriptor: "abc"));
        platform.Dispatch(new KeyEventArgs { Character = 'A', Device = new(1, descriptor: "abc") });
        handler.GetSnapshot().Count.Should().Be(1);
    }

    [Fact]
    public void HandleKey_EarlierHandlerMutatesWindow_PreservesRouting()
    {
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance);
        var other = new object();
        using var second = service.AttachPlatformView(other);
        var window = new object();
        using var lease = service.AttachPlatformView(window);
        var handler = new KeyboardRecorder();
        service.RegisterHandler(new WindowChangingHandler(KeyboardWindowIdentity.Get(other)), priority: 10);
        service.RegisterHandler(handler, new KeyboardDeviceFilter { WindowId = KeyboardWindowIdentity.Get(other) });
        platform.Dispatch(new KeyEventArgs { Character = 'A', WindowId = KeyboardWindowIdentity.Get(window) });
        handler.GetSnapshot().Should().BeEmpty();
    }

    [Fact]
    public void Dispose_OneOfTwoWindows_OnlyCancelsItsQueuedAction()
    {
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance);
        var first = new object();
        var second = new object();
        var lease = service.AttachPlatformView(first);
        using var other = service.AttachPlatformView(second);
        var queue = new QueuedKeyboardDispatcher();
        var handler = new HotkeyHandler { Execution = new KeyboardActionDispatcher(queue) };
        var calls = new List<char>();
        using var a = handler.RegisterHotkey("A", () => calls.Add('A'));
        using var b = handler.RegisterHotkey("B", () => calls.Add('B'));
        service.RegisterHandler(handler);
        platform.Dispatch(new KeyEventArgs { Character = 'A', WindowId = KeyboardWindowIdentity.Get(first) });
        platform.Dispatch(new KeyEventArgs { Character = 'B', WindowId = KeyboardWindowIdentity.Get(second) });
        lease.Dispose();
        using var reopened = service.AttachPlatformView(first);
        queue.Drain();
        calls.Should().Equal('B');
    }

    [Theory]
    [InlineData(FocusInterruptionPolicy.Preserve, "AB")]
    [InlineData(FocusInterruptionPolicy.ResetPartialInput, "B")]
    public void Dispatch_PasswordInput_InterruptsOnlyMatchingScanner(FocusInterruptionPolicy policy, string expected)
    {
        var platform = new FakePlatformKeyHandler();
        var options = new KeyHandlerOptions
        {
            FocusPolicy = KeyboardFocusPolicy.IgnorePasswordInput,
            FocusInterruption = policy
        };
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("scanner") { MinLength = 1, EndDelimiter = "!" });
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance, options);
        using var lease = service.AttachPlatformView(new object());
        using var handler = new BarcodeHandler(options, new FakeTimeProvider());
        var calls = new List<string>();
        handler.BarcodeScanned += (_, value) => calls.Add(value);
        service.RegisterHandler(handler);
        platform.Dispatch(new KeyEventArgs { Character = 'A', Device = new(1) });
        platform.Dispatch(new KeyEventArgs { Character = 'C', Device = new(2) });
        platform.Dispatch(new KeyEventArgs { Character = 'X', Device = new(1), FocusKind = KeyboardFocusKind.Password });
        platform.Dispatch(new KeyEventArgs { Text = "B!", Device = new(1) });
        platform.Dispatch(new KeyEventArgs { Text = "D!", Device = new(2) });
        calls.Should().Equal(expected, "CD");
    }

    [Fact]
    public void Parse_UnicodeSeparators_PreservesCanonicalGestures()
    {
        for (var code = 0; code <= char.MaxValue; code++)
        {
            var character = (char)code;
            if (!char.IsWhiteSpace(character) || char.IsControl(character)) continue;
            foreach (var modifiers in new[] { KeyModifiers.None, KeyModifiers.Control | KeyModifiers.Shift })
            {
                var gesture = new KeyGesture(character, modifiers);
                KeyGesture.Parse(gesture.ToString()).Should().Be(gesture);
            }
        }
    }

    [Fact]
    public void RegisterHandler_EmptyAndAbsentFilters_DeliversOnce()
    {
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance);
        var handler = new KeyboardRecorder();
        service.RegisterHandler(handler);
        service.RegisterHandler(handler, new KeyboardDeviceFilter());
        platform.Dispatch(new KeyEventArgs { Character = 'A' });
        handler.GetSnapshot().Count.Should().Be(1);
    }
}
