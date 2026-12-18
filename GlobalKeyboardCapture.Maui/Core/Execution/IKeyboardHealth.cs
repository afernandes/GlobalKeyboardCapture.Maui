namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Reads anonymous, service-local capture counters on demand.</summary>
public interface IKeyboardHealth
{
    /// <summary>Returns a detached snapshot. Inactivity alone is not a hardware failure.</summary>
    KeyboardHealthSnapshot GetSnapshot();
}
