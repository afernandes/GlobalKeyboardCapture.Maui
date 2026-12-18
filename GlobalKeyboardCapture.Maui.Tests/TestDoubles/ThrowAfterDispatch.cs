using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Tests.TestDoubles;

internal sealed class ThrowAfterDispatch : IKeyboardDispatcher
{
    public void Dispatch(Action action)
    {
        action();
        throw new InvalidOperationException("Callback already ran.");
    }
}
