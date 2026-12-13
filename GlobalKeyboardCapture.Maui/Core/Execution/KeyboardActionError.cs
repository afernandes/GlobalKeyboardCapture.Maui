namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Describes a failed consumer callback without capturing keyboard content.</summary>
public sealed class KeyboardActionError(string operation, Exception exception) : EventArgs
{
    /// <summary>Gets the operation that failed.</summary>
    public string Operation { get; } = operation;
    /// <summary>Gets the original exception.</summary>
    public Exception Exception { get; } = exception;
}
