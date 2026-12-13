namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Schedules keyboard actions on the MAUI main thread.</summary>
public sealed class MainThreadKeyboardDispatcher : IKeyboardDispatcher
{
    /// <inheritdoc/>
    public void Dispatch(Action action) => MainThread.BeginInvokeOnMainThread(action);
}
