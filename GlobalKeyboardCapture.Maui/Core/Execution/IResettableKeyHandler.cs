namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Clears deferred actions and partial input when capture participation ends.</summary>
public interface IResettableKeyHandler
{
    /// <summary>Cancels pending work without removing configured commands.</summary>
    void ResetInput();
}
