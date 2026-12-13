using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>A detached input recording with monotonic elapsed time.</summary>
public sealed class KeyboardRecordingEntry
{
    private readonly KeyEventArgs _snapshot;
    internal KeyboardRecordingEntry(TimeSpan elapsed, KeyEventArgs snapshot, bool containsContent)
    {
        Elapsed = elapsed;
        _snapshot = snapshot;
        ContainsContent = containsContent;
    }
    /// <summary>Elapsed time from recording start.</summary>
    public TimeSpan Elapsed { get; }
    /// <summary>Whether explicit opt-in permitted replayable key content.</summary>
    public bool ContainsContent { get; }
    /// <summary>Returns an independent copy without a native event reference.</summary>
    public KeyEventArgs GetEvent() => _snapshot.CreateSnapshot();
}
