using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class AuditRegressionTests
{
    [Fact]
    public void HandleKey_DifferentProfileTerminators_PreservesOtherProfilePayload()
    {
        var options = new KeyHandlerOptions();
        var first = new BarcodeScannerProfile("semicolon") { MinLength = 3 };
        first.TerminatorKeys.Clear();
        first.TerminatorCharacters.Add(';');
        options.BarcodeProfiles.Add(first);
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("enter") { MinLength = 3 });
        using var handler = new BarcodeHandler(options, new FakeTimeProvider());
        var scans = new List<string>();
        handler.BarcodeScanned += (_, value) => scans.Add(value);
        foreach (var character in "ABC;") handler.HandleKey(new KeyEventArgs { Character = character });
        handler.HandleKey(new KeyEventArgs { Key = KeyboardKey.Enter });
        scans.Should().Equal("ABC", "ABC;");
    }
    [Fact]
    public void HandleKey_InterleavedDevices_PreservesBothScans()
    {
        using var handler = new BarcodeHandler(new KeyHandlerOptions { MinBarcodeLength = 3 }, new FakeTimeProvider());
        var scans = new List<string>();
        handler.BarcodeScanned += (_, value) => scans.Add(value);
        foreach (var pair in "ABC".Zip("XYZ"))
        {
            handler.HandleKey(new KeyEventArgs { Character = pair.First, Device = new(1) });
            handler.HandleKey(new KeyEventArgs { Character = pair.Second, Device = new(2) });
        }
        handler.HandleKey(new KeyEventArgs { Key = KeyboardKey.Enter, Device = new(1) });
        handler.HandleKey(new KeyEventArgs { Key = KeyboardKey.Enter, Device = new(2) });
        scans.Should().Equal("ABC", "XYZ");
    }

    [Fact]
    public void HandleKey_TextShiftAndSpace_PreservesPayloadAndReportsSubscriberFailure()
    {
        using var handler = new BarcodeHandler(new KeyHandlerOptions { MinBarcodeLength = 3 }, new FakeTimeProvider());
        var errors = 0;
        string? value = null;
        handler.Execution.Failed += (_, _) => errors++;
        handler.BarcodeScanned += (_, _) => throw new InvalidOperationException("observer");
        handler.ScanCompleted += (_, scan) => value = scan.Value;
        var shifted = new KeyEventArgs { Character = 'A', Text = "á🙂", ShiftKey = true };
        handler.ShouldHandle(shifted).Should().BeTrue();
        handler.HandleKey(shifted);
        handler.HandleKey(new KeyEventArgs { Key = KeyboardKey.Space });
        handler.HandleKey(new KeyEventArgs { Character = 'B', Text = "b" });
        handler.HandleKey(new KeyEventArgs { Key = KeyboardKey.Enter });
        value.Should().Be("á🙂 b");
        errors.Should().Be(1);
    }

    [Fact]
    public void HandleKey_ThreeNestedSequences_ExecutesLongestCompleted()
    {
        var time = new FakeTimeProvider();
        using var handler = new KeySequenceHandler(time, SequenceOverlapPolicy.PreferLongest);
        var actions = new List<string>();
        foreach (var sequence in new[] { "AB", "ABC", "ABCD" })
            handler.RegisterSequence(sequence.Select(c => c.ToString()).ToArray(), () => actions.Add(sequence), TimeSpan.FromMilliseconds(100));
        foreach (var c in "ABC") handler.HandleKey(new KeyEventArgs { Character = c });
        time.Advance(TimeSpan.FromMilliseconds(101));
        actions.Should().Equal("ABC");
        time.ActiveTimerCount.Should().Be(0);
    }

    [Fact]
    public void HandleKey_RepeatedPrefix_FindsOverlappingMatch()
    {
        using var handler = new KeySequenceHandler(new FakeTimeProvider());
        var calls = 0;
        handler.RegisterSequence(["A", "A", "B"], () => calls++);
        foreach (var c in "AAAB") handler.HandleKey(new KeyEventArgs { Character = c });
        calls.Should().Be(1);
    }

    [Fact]
    public void HandleKey_DifferentDevices_DoesNotCombineSequence()
    {
        using var handler = new KeySequenceHandler(new FakeTimeProvider());
        var calls = 0;
        handler.RegisterSequence(["A", "B"], () => calls++);
        handler.HandleKey(new KeyEventArgs { Character = 'A', Device = new(1) });
        handler.HandleKey(new KeyEventArgs { Character = 'B', Device = new(2) });
        calls.Should().Be(0);
    }

    [Fact]
    public void GetProgressSnapshot_IdleTimeout_ClearsAndNotifies()
    {
        var time = new FakeTimeProvider();
        using var handler = new KeySequenceHandler(time);
        handler.RegisterSequence(["A", "B"], () => { }, TimeSpan.FromMilliseconds(100));
        handler.HandleKey(new KeyEventArgs { Character = 'A' });
        var changes = 0;
        handler.ProgressChanged += (_, _) => changes++;
        time.Advance(TimeSpan.FromMilliseconds(101));
        handler.GetProgressSnapshot()[0].MatchedGestureCount.Should().Be(0);
        changes.Should().Be(1);
    }

    [Fact]
    public void SuspendCapture_PendingSequence_CancelsAction()
    {
        var time = new FakeTimeProvider();
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance);
        using var handler = new KeySequenceHandler(time, SequenceOverlapPolicy.PreferLongest);
        var calls = 0;
        handler.RegisterSequence(["A", "B"], () => calls++);
        handler.RegisterSequence(["A", "B", "C"], () => calls++);
        service.RegisterHandler(handler);
        platform.Dispatch(new KeyEventArgs { Character = 'A' });
        platform.Dispatch(new KeyEventArgs { Character = 'B' });
        using var suspension = service.SuspendCapture();
        time.Advance(TimeSpan.FromSeconds(2));
        calls.Should().Be(0);
    }

    [Fact]
    public void Key_InvalidAssignment_PreservesPreviousValue()
    {
        var key = new KeyEventArgs { Key = KeyboardKey.Enter };
        Action assign = () => key.Key = KeyboardKey.Character;
        assign.Should().Throw<ArgumentException>();
        key.Key.Should().Be(KeyboardKey.Enter);
    }

    [Theory]
    [InlineData('\0')]
    [InlineData('\ud800')]
    public void TryFromEvent_InvalidCharacter_ReturnsFalse(char character)
    {
        KeyGesture.TryFromEvent(new KeyEventArgs { Character = character }, out _).Should().BeFalse();
    }

    [Fact]
    public void KeyGesture_UndefinedEnum_RejectsValue()
    {
        Action create = () => _ = new KeyGesture((KeyboardKey)999);
        create.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void IsCapturing_NoNativeAttachment_ReturnsFalse()
    {
        using var service = new KeyHandlerService(new FakePlatformKeyHandler(), NullLogger<KeyHandlerService>.Instance);
        service.IsCapturing.Should().BeFalse();
    }

    [Fact]
    public void HandleKey_UnregisteredBeforeUiDispatch_DoesNotExecute()
    {
        var dispatcher = new QueuedKeyboardDispatcher();
        var handler = new HotkeyHandler { Execution = new KeyboardActionDispatcher(dispatcher) };
        var calls = 0;
        var token = handler.RegisterHotkey("A", () => calls++);
        handler.HandleKey(new KeyEventArgs { Character = 'A' });
        token.Dispose();
        dispatcher.Drain();
        calls.Should().Be(0);
    }
}
