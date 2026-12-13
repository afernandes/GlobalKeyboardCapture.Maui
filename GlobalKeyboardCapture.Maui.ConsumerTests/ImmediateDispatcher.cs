using GlobalKeyboardCapture.Maui.Core.Execution;

namespace GlobalKeyboardCapture.Maui.ConsumerTests;

internal sealed class ImmediateDispatcher : IKeyboardDispatcher
{
    public void Dispatch(Action action) => action();
}
