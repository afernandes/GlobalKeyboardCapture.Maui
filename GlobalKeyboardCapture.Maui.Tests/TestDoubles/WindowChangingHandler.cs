using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Tests.TestDoubles;

internal sealed class WindowChangingHandler(long windowId) : GlobalKeyboardCapture.Maui.Core.Interfaces.IKeyHandler
{
    public bool ShouldHandle(KeyEventArgs key) => true;

    public void HandleKey(KeyEventArgs key) => key.WindowId = windowId;
}
