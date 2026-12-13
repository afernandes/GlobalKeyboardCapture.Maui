using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class KeyboardFeatureTests
{
    [Fact]
    public void GetBindingConflicts_IndependentScopes_ReportsActivePotentialOverlap()
    {
        using var service = new KeyHandlerService(new FakePlatformKeyHandler(), NullLogger<KeyHandlerService>.Instance);
        var first = new HotkeyHandler();
        var second = new HotkeyHandler();
        first.RegisterHotkey("Ctrl+S", () => { });
        second.RegisterHotkey("Ctrl+S", () => { });
        using var scope = service.CreateScope("modal");
        service.RegisterHandler(first);
        scope.RegisterHandler(second, 100);
        var conflict = service.GetBindingConflicts().Single();
        conflict.FirstPriority.Should().Be(100);
        conflict.FirstScope.Should().Be("modal");
        scope.IsEnabled = false;
        service.GetBindingConflicts().Should().BeEmpty();
    }

    [Fact]
    public void Dispose_SequenceTokenBeforeUiDispatch_CancelsQueuedCompletion()
    {
        var dispatcher = new QueuedKeyboardDispatcher();
        using var handler = new KeySequenceHandler(new FakeTimeProvider()) { Execution = new KeyboardActionDispatcher(dispatcher) };
        var calls = 0;
        var token = handler.RegisterSequence(["A", "B"], () => calls++);
        handler.HandleKey(new KeyEventArgs { Character = 'A' });
        handler.HandleKey(new KeyEventArgs { Character = 'B' });
        token.Dispose();
        dispatcher.Drain();
        calls.Should().Be(0);
    }

    [Fact]
    public void HandleKey_RepeatedCompletedSuffix_FindsBothMatches()
    {
        using var handler = new KeySequenceHandler(new FakeTimeProvider());
        var calls = 0;
        handler.RegisterSequence(["A", "A", "A"], () => calls++);
        foreach (var character in "AAAA") handler.HandleKey(new KeyEventArgs { Character = character });
        calls.Should().Be(2);
    }
    [Fact]
    public void RegisterHotkey_NumpadBinding_PrefersSpecificLocation()
    {
        var handler = new HotkeyHandler();
        var calls = new List<string>();
        handler.RegisterHotkey("Enter", () => calls.Add("any"));
        var binding = new KeyBinding(new KeyGesture(KeyboardKey.Enter), KeyLocation.Numpad);
        handler.RegisterHotkey(binding, () => calls.Add("numpad"));
        handler.HandleKey(new KeyEventArgs { Key = KeyboardKey.Enter, Location = KeyLocation.Standard });
        handler.HandleKey(new KeyEventArgs { Key = KeyboardKey.Enter, Location = KeyLocation.Numpad });
        calls.Should().Equal("any", "numpad");
        handler.GetConflicts(binding).Should().HaveCount(2);
        handler.TryRegisterHotkey(binding, () => { }, out var token).Should().BeFalse();
        token.Should().BeNull();
    }

    [Fact]
    public void Dispose_OldLocationToken_PreservesReplacement()
    {
        var handler = new HotkeyHandler();
        var binding = new KeyBinding(new KeyGesture(KeyboardKey.Enter), KeyLocation.Numpad);
        var old = handler.RegisterHotkey(binding, () => { });
        var calls = 0;
        handler.RegisterHotkey(binding, () => calls++);
        old.Dispose();
        handler.HandleKey(new KeyEventArgs { Key = KeyboardKey.Enter, Location = KeyLocation.Numpad });
        calls.Should().Be(1);
    }

    [Fact]
    public void DiagnosticEvent_DefaultPrivacy_RemovesContentAndDeviceIdentity()
    {
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance,
            new KeyHandlerOptions { EnableDiagnostics = true });
        KeyboardDiagnosticEventArgs? observed = null;
        service.DiagnosticEvent += (_, _) => throw new InvalidOperationException("observer");
        service.DiagnosticEvent += (_, diagnostic) => observed = diagnostic;
        platform.Dispatch(new KeyEventArgs
        {
            Character = 'P',
            Text = "password",
            NativeKeyCode = 80,
            NativeScanCode = 25,
            Device = new(1, "personal device")
        });
        observed.Should().NotBeNull();
        observed!.NormalizedKey.Should().BeNull();
        observed.NativeKeyCode.Should().Be(0);
        observed.NativeScanCode.Should().Be(0);
        observed.Device.Should().BeNull();
    }

    [Fact]
    public async Task ReplayAsync_OptedInRecording_ReplaysDetachedEventsInOrder()
    {
        var time = new FakeTimeProvider();
        var recorder = new KeyboardRecorder(2, true, time);
        var original = new KeyEventArgs { Character = 'A', Text = "á", PlatformEvent = new object() };
        recorder.HandleKey(original);
        original.Character = 'X';
        time.Advance(TimeSpan.FromMilliseconds(20));
        recorder.HandleKey(new KeyEventArgs { Character = 'B' });
        var target = new RecordingKeyHandler();
        await KeyboardRecorder.ReplayAsync(recorder.GetSnapshot(), target,
            cancellationToken: TestContext.Current.CancellationToken);
        target.HandledKeys.Select(key => key.Character).Should().Equal('A', 'B');
        target.HandledKeys[0].Text.Should().Be("á");
        target.HandledKeys[0].PlatformEvent.Should().BeNull();
    }

    [Fact]
    public async Task ReplayAsync_RedactedRecording_RefusesContentReplay()
    {
        var recorder = new KeyboardRecorder(1);
        recorder.HandleKey(new KeyEventArgs { Character = 'A' });
        recorder.HandleKey(new KeyEventArgs { Character = 'B' });
        var entries = recorder.GetSnapshot();
        entries.Should().HaveCount(1);
        entries[0].GetEvent().Character.Should().BeNull();
        Func<Task> replay = () => KeyboardRecorder.ReplayAsync(entries, new RecordingKeyHandler());
        await replay.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public void CaptureState_AttachSuspendDetach_ReportsSeparateStates()
    {
        using var service = new KeyHandlerService(new FakePlatformKeyHandler(), NullLogger<KeyHandlerService>.Instance);
        service.CaptureState.IsEnabled.Should().BeTrue();
        service.CaptureState.IsCapturing.Should().BeFalse();
        using var attachment = service.AttachPlatformView(new object());
        service.CaptureState.IsCapturing.Should().BeTrue();
        using var suspension = service.SuspendCapture();
        service.CaptureState.IsEnabled.Should().BeFalse();
        service.CaptureState.AttachedViews.Should().Be(1);
    }
}
