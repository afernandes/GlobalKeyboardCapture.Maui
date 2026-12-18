namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Exposes anonymous counters for troubleshooting.</summary>
public interface IKeyboardHealthDetails
{
    /// <summary>Reads independent counters without blocking input during collection.</summary>
    KeyboardHealthDetails GetDetailedSnapshot();
}
