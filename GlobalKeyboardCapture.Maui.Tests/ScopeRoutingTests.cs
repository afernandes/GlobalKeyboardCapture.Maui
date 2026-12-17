using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class ScopeRoutingTests
{
    [Fact]
    public void Dispatch_ExclusiveChild_RestrictsOnlyMatchingDeviceAndInheritsParent()
    {
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance);
        using var parent = service.CreateScope(new KeyboardDeviceFilter(1), "parent");
        using var popup = parent.CreateChildScope("popup", CaptureScopeMode.Exclusive);
        using var child = popup.CreateChildScope("field", CaptureScopeMode.Disabled);
        var global = new KeyboardRecorder();
        var local = new KeyboardRecorder();
        service.RegisterHandler(global);
        child.RegisterHandler(local);
        void Send(int id) => platform.Dispatch(new KeyEventArgs { Character = 'A', Device = new(id) });
        Send(1);
        child.IsEnabled = true;
        Send(1);
        Send(2);
        parent.IsEnabled = false;
        Send(1);
        child.IsEnabled.Should().BeFalse();
        parent.Dispose();
        Send(1);
        local.GetSnapshot().Count.Should().Be(1);
        global.GetSnapshot().Count.Should().Be(3);
        service.HandlerCount.Should().Be(1);
    }

    [Fact]
    public void Dispatch_BubblingChild_OnlyForwardsUnhandledEvents()
    {
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance);
        using var parent = service.CreateScope("parent");
        using var popup = parent.CreateChildScope("popup", CaptureScopeMode.Bubble);
        var global = new KeyboardRecorder();
        var ancestor = new KeyboardRecorder();
        var handler = new HotkeyHandler();
        using var action = handler.RegisterHotkey("A", () => { });
        service.RegisterHandler(global, 100);
        parent.RegisterHandler(ancestor, 50);
        popup.RegisterHandler(handler);
        platform.Dispatch(new KeyEventArgs { Character = 'A' });
        global.GetSnapshot().Should().BeEmpty();
        ancestor.GetSnapshot().Should().BeEmpty();
        platform.Dispatch(new KeyEventArgs { Character = 'B' });
        global.GetSnapshot().Count.Should().Be(1);
        ancestor.GetSnapshot().Count.Should().Be(1);
    }
}
