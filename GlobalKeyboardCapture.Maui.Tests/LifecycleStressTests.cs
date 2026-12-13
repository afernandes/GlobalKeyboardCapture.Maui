using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class LifecycleStressTests
{
    [Fact]
    public void CaptureState_MilCiclosDeScopesEViews_NaoMantemRegistrosNemAcoesPendentes()
    {
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance);
        IKeyboardCaptureStateProvider state = service;
        IKeyboardBindingInspector inspector = service;
        var dispatcher = new QueuedKeyboardDispatcher();
        var calls = 0;
        for (var cycle = 0; cycle < 1000; cycle++)
        {
            var view = new object();
            var firstLease = service.AttachPlatformView(view);
            var secondLease = service.AttachPlatformView(view);
            Assert.Equal(1, state.CaptureState.AttachedViews);
            var snapshot = state.CaptureState;
            var hotkeys = new HotkeyHandler { Execution = new KeyboardActionDispatcher(dispatcher) };
            using var binding = hotkeys.RegisterHotkey("A", () => calls++);
            var scope = service.CreateScope("page");
            scope.RegisterHandler(hotkeys);
            platform.Dispatch(new KeyEventArgs { Character = 'A' });
            using (service.SuspendCapture())
            {
                Assert.False(state.CaptureState.IsCapturing);
                Assert.True(snapshot.IsCapturing);
            }
            scope.Dispose();
            scope.Dispose();
            dispatcher.Drain();
            firstLease.Dispose();
            Assert.True(state.CaptureState.IsCapturing);
            secondLease.Dispose();
            secondLease.Dispose();
            Assert.False(state.CaptureState.IsCapturing);
            Assert.Equal(0, service.HandlerCount);
            Assert.Empty(inspector.GetBindingConflicts());
        }
        Assert.Equal(0, calls);
        Assert.Equal(1000, platform.InitializeCallCount);
        Assert.Equal(1000, platform.DetachCallCount);
    }
}
