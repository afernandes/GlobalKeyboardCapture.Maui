using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Tests.TestDoubles;

internal sealed class IntermittentDispatcher : IKeyboardDispatcher
{
    private int _count;
    public void Dispatch(Action action)
    {
        if (Interlocked.Increment(ref _count) == 3)
            throw new InvalidOperationException("Dispatcher busy");
        action();
    }
}
