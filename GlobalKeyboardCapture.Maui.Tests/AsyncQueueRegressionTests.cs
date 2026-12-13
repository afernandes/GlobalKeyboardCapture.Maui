using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class AsyncQueueRegressionTests
{
    [Fact]
    public async Task Stop_CemCiclosSaturados_CancelaAtivoEDescartaPendencias()
    {
        for (var cycle = 0; cycle < 100; cycle++)
        {
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var errors = new System.Collections.Concurrent.ConcurrentQueue<Exception>();
            var calls = 0;
            var queue = new AsyncKeyboardQueue(2, async (_, token) =>
            {
                Interlocked.Increment(ref calls);
                started.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }, errors.Enqueue);
            try
            {
                Assert.True(queue.TryEnqueue(new KeyEventArgs { Character = 'A' }));
                await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                Assert.True(queue.TryEnqueue(new KeyEventArgs { Character = 'B' }));
                Assert.True(queue.TryEnqueue(new KeyEventArgs { Character = 'C' }));
                Assert.False(queue.TryEnqueue(new KeyEventArgs { Character = 'D' }));
            }
            finally
            {
                queue.Stop();
                queue.Stop();
                await queue.Completion.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            }
            Assert.Equal(1, calls);
            Assert.Empty(errors);
            Assert.False(queue.TryEnqueue(new KeyEventArgs { Character = 'E' }));
        }
    }

    [Fact]
    public async Task TryEnqueue_FullQueue_RejectsNewestAndPreservesOrder()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var received = new List<char?>();
        var queue = new AsyncKeyboardQueue(2, async (key, token) =>
        {
            if (key.Character == 'A')
            {
                started.SetResult();
                await release.Task.WaitAsync(token);
            }
            received.Add(key.Character);
            if (key.Character == 'C') finished.SetResult();
        }, exception => throw new InvalidOperationException("Unexpected queue error", exception));
        try
        {
            queue.TryEnqueue(new KeyEventArgs { Character = 'A' }).Should().BeTrue();
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            queue.TryEnqueue(new KeyEventArgs { Character = 'B' }).Should().BeTrue();
            queue.TryEnqueue(new KeyEventArgs { Character = 'C' }).Should().BeTrue();
            queue.TryEnqueue(new KeyEventArgs { Character = 'D' }).Should().BeFalse();
            release.SetResult();
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            received.Should().Equal('A', 'B', 'C');
        }
        finally { queue.Stop(); }
        await queue.Completion;
    }

    [Fact]
    public async Task Dispose_ThrowingCancellationCallback_StillCleansNativeAdapter()
    {
        var platform = new FakePlatformKeyHandler();
        var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance);
        var handler = new ThrowingCancellationHandler();
        service.RegisterHandler(handler);
        platform.Dispatch(new KeyEventArgs { Character = 'A' });
        await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Action dispose = service.Dispose;
        dispose.Should().NotThrow();
        platform.CleanedUp.Should().BeTrue();
        await service.DisposeAsync();
    }

    [Fact]
    public void DisableScope_QueuedUiAction_CancelsAction()
    {
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance);
        var dispatcher = new QueuedKeyboardDispatcher();
        var handler = new HotkeyHandler { Execution = new KeyboardActionDispatcher(dispatcher) };
        var calls = 0;
        handler.RegisterHotkey("A", () => calls++);
        using var scope = service.CreateScope();
        scope.RegisterHandler(handler);
        platform.Dispatch(new KeyEventArgs { Character = 'A' });
        scope.IsEnabled = false;
        dispatcher.Drain();
        calls.Should().Be(0);
    }
}
