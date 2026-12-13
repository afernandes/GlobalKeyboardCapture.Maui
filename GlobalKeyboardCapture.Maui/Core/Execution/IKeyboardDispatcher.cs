namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Schedules an action on the consumer's UI context.</summary>
public interface IKeyboardDispatcher
{
    /// <summary>Schedules the action without blocking native input.</summary>
    void Dispatch(Action action);
}
