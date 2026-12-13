using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class CaptureReliabilityTests
{
    [Fact]
    public async Task DisposeAsync_UnregisterInProgress_WaitsForRetiringWorker()
    {
        var input = new FakePlatformKeyHandler();
        var service = new KeyHandlerService(input, NullLogger<KeyHandlerService>.Instance);
        var handler = new RetiringHandler();
        var token = service.RegisterHandler(handler);
        var ct = TestContext.Current.CancellationToken;
        input.Dispatch(new KeyEventArgs { Character = 'A' });
        await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        var removal = Task.Run(token.Dispose, ct);
        try
        {
            await handler.Canceling.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.False(service.DisposeAsync().IsCompleted);
        }
        finally
        {
            handler.Release.TrySetResult();
            await removal;
            await service.DisposeAsync();
        }
    }

    [Fact]
    public void UnregisterHandler_DuringDispatch_SkipsPendingInvocation()
    {
        var input = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(input, NullLogger<KeyHandlerService>.Instance);
        var removed = new RecordingKeyHandler();
        using var token = service.RegisterHandler(removed);
        service.RegisterHandler(new RecordingKeyHandler(onHandle: _ => token.Dispose()), 10);
        input.Dispatch(new KeyEventArgs { Character = 'A' });
        Assert.Empty(removed.HandledKeys);
    }

    [Fact]
    public void HandleKey_DeviceChanges_PreservesCompletionAndUpdatesProgress()
    {
        var ui = new QueuedKeyboardDispatcher();
        using var handler = new KeySequenceHandler { Execution = new KeyboardActionDispatcher(ui) };
        var calls = 0;
        var notifications = 0;
        handler.ProgressChanged += (_, _) => notifications++;
        handler.RegisterSequence(new[] { "A", "B" }, () => calls++);
        handler.HandleKey(new KeyEventArgs { Character = 'A', Device = new(1) });
        handler.HandleKey(new KeyEventArgs { Character = 'X', Device = new(2) });
        ui.Drain();
        Assert.Equal(2, notifications);
        handler.HandleKey(new KeyEventArgs { Character = 'A', Device = new(1) });
        handler.HandleKey(new KeyEventArgs { Character = 'B', Device = new(1) });
        handler.HandleKey(new KeyEventArgs { Character = 'X', Device = new(2) });
        ui.Drain();
        Assert.Equal(1, calls);
    }

    [Fact]
    public void HandleKey_WindowAndFocusFilters_OnlyDispatchesMatchingInput()
    {
        var input = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(input, NullLogger<KeyHandlerService>.Instance,
            new KeyHandlerOptions { FocusPolicy = KeyboardFocusPolicy.IgnoreTextInput });
        var handler = new RecordingKeyHandler();
        service.RegisterHandler(handler, new KeyboardDeviceFilter { WindowId = 2 });
        input.Dispatch(new KeyEventArgs { WindowId = 1 });
        input.Dispatch(new KeyEventArgs { WindowId = 2, FocusKind = KeyboardFocusKind.Password });
        input.Dispatch(new KeyEventArgs { WindowId = 2, FocusKind = KeyboardFocusKind.Text });
        input.Dispatch(new KeyEventArgs { WindowId = 2, FocusKind = KeyboardFocusKind.Other });
        Assert.Equal(KeyboardFocusKind.Other, Assert.Single(handler.HandledKeys).FocusKind);
    }

    [Fact]
    public void Update_ReconnectionWithSameId_AssignsNewIdentity()
    {
        var devices = new KeyboardDeviceRegistry();
        var changes = new List<string>();
        devices.DeviceConnected += (_, _) => changes.Add("connected");
        devices.DeviceDisconnected += (_, _) => changes.Add("removed");
        devices.DeviceChanged += (_, _) => changes.Add("changed");
        devices.Update(new(1));
        var original = Assert.Single(devices.Devices);
        devices.Update(new(1, "new name"));
        Assert.Equal(original.ConnectionId, devices.Find(1)!.ConnectionId);
        devices.Remove(1);
        devices.Update(new(1));
        Assert.NotEqual(original.ConnectionId, devices.Find(1)!.ConnectionId);
        Assert.Equal(new[] { "connected", "changed", "removed", "connected" }, changes);
    }

    [Fact]
    public void RegisterCommand_DisabledCommand_PassesThroughUntilEnabled()
    {
        var handler = new HotkeyHandler();
        var command = new TestCommand();
        handler.RegisterCommand("A", command, "parameter");
        var key = new KeyEventArgs { Character = 'A' };
        handler.HandleKey(key);
        Assert.False(key.Handled);
        command.Enabled = true;
        handler.HandleKey(key);
        Assert.True(key.Handled);
        Assert.Equal("parameter", command.Received);
    }

    [Fact]
    public async Task ResetInput_QueuedHotkey_CancelsCurrentAndDropsPending()
    {
        var handler = new HotkeyHandler();
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        using var registration = handler.RegisterHotkeyAsync("A", async token =>
        {
            Interlocked.Increment(ref calls);
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                canceled.TrySetResult();
            }
        }, KeyboardConcurrencyPolicy.Queue);
        handler.HandleKey(new KeyEventArgs { Character = 'A' });
        handler.HandleKey(new KeyEventArgs { Character = 'A' });
        handler.ResetInput();
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void RegisterHotkeyAsync_QueueFull_ReportsRejectionWithoutBlocking()
    {
        var handler = new HotkeyHandler();
        KeyboardActionError? observed = null;
        handler.Execution.Failed += (_, error) => observed = error;
        using var registration = handler.RegisterHotkeyAsync("A",
            token => Task.Delay(Timeout.InfiniteTimeSpan, token), KeyboardConcurrencyPolicy.Queue, capacity: 1);
        handler.HandleKey(new KeyEventArgs { Character = 'A' });
        handler.HandleKey(new KeyEventArgs { Character = 'A' });
        Assert.Null(observed);
        handler.HandleKey(new KeyEventArgs { Character = 'A' });
        Assert.IsType<InvalidOperationException>(observed?.Exception);
    }

    [Fact]
    public void RegisterHotkeyAsync_FaultedTask_ReportsFailure()
    {
        var handler = new HotkeyHandler();
        KeyboardActionError? observed = null;
        handler.Execution.Failed += (_, error) => observed = error;
        using var registration = handler.RegisterHotkeyAsync("A", _ => Task.FromException(new InvalidOperationException()));
        handler.HandleKey(new KeyEventArgs { Character = 'A' });
        Assert.IsType<InvalidOperationException>(observed?.Exception);
    }

    [Theory]
    [InlineData(KeyboardConcurrencyPolicy.IgnoreWhileRunning, 1)]
    [InlineData(KeyboardConcurrencyPolicy.KeepLatest, 2)]
    [InlineData(KeyboardConcurrencyPolicy.Queue, 3)]
    [InlineData(KeyboardConcurrencyPolicy.Parallel, 3)]
    [InlineData(KeyboardConcurrencyPolicy.CancelPrevious, 3)]
    public async Task RegisterHotkeyAsync_RepeatedInput_RespectsPolicy(KeyboardConcurrencyPolicy policy, int expected)
    {
        var handler = new HotkeyHandler();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        using var registration = handler.RegisterHotkeyAsync("A", async token =>
        {
            int current = Interlocked.Increment(ref calls);
            await release.Task.WaitAsync(token);
            if (current == expected) done.TrySetResult();
        }, policy);
        for (int i = 0; i < 3; i++) handler.HandleKey(new KeyEventArgs { Character = 'A' });
        Assert.Equal(policy is KeyboardConcurrencyPolicy.Parallel or KeyboardConcurrencyPolicy.CancelPrevious ? 3 : 1, calls);
        release.SetResult();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(expected, calls);
    }
}
