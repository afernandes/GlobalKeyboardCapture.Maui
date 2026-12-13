using GlobalKeyboardCapture.Maui.Core.Execution;

namespace GlobalKeyboardCapture.Maui.Tests.TestDoubles;

internal sealed class QueuedKeyboardDispatcher : IKeyboardDispatcher
{
    private readonly Queue<Action> _actions = [];
    public void Dispatch(Action action) => _actions.Enqueue(action);
    public void Drain()
    {
        while (_actions.TryDequeue(out var action)) action();
    }
}
