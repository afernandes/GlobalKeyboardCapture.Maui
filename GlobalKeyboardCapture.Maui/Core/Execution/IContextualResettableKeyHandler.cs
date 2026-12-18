namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Resets only the input sources affected by a lifecycle or routing transition.</summary>
public interface IContextualResettableKeyHandler : IResettableKeyHandler
{
    /// <summary>Invalidates state for matching input sources.</summary>
    void ResetInput(KeyboardInputContext context);
}
