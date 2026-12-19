using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

// Enqueue and invalidate under the handler lock. Only invoke application code outside it.
internal sealed class SequenceActionDispatcher(object gate)
{
    private readonly HashSet<SequenceInvocation> _queued = [];

    internal void Enqueue(SequenceInvocation item) => _queued.Add(item);
    internal void Cancel(Func<KeyEventArgs, bool> matches) => _queued.RemoveWhere(item => item.Matches(matches));
    internal void Clear() => _queued.Clear();

    internal bool Dispatch(SequenceInvocation item, KeyboardActionDispatcher execution, Func<SequenceRegistration, bool> current)
    {
        bool TryStart()
        {
            lock (gate)
                return _queued.Remove(item) && !item.Lifetime.IsCancellationRequested && current(item.Registration);
        }

        return execution.Dispatch(item.Registration.Action, "SequenceAction", TryStart,
            () => { lock (gate) _queued.Remove(item); });
    }
}
