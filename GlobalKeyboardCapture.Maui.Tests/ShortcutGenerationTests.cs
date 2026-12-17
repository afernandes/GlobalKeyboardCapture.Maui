using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class ShortcutGenerationTests
{
    [Fact]
    public void RegisterKeyboardShortcuts_CompiledMethods_DisposesBothRegistrations()
    {
        var target = new ShortcutTarget();
        var handler = new HotkeyHandler();
        using var token = target.RegisterKeyboardShortcuts(handler);
        handler.HandleKey(new KeyEventArgs { Key = KeyboardKey.Enter, ControlKey = true });
        handler.HandleKey(new KeyEventArgs { Key = KeyboardKey.F9 });
        Assert.Equal(2, target.Count);
        token.Dispose();
        Assert.Empty(handler.RegisteredBindings);
    }
}
