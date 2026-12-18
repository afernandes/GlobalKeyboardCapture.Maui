using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class ScannerFrame(ScannerState[] states, KeyboardSourceId origin)
{
    internal ScannerState[] States { get; } = states;
    internal KeyboardSourceId Origin { get; } = origin;
    internal PendingBoundary? Pending { get; private set; }

    internal void SetPending(PendingBoundary? next)
    {
        Pending?.Timer?.Dispose();
        Pending = next;
    }

    internal void Reset()
    {
        SetPending(null);
        foreach (var state in States) state.Reset();
    }

    internal ScannerProgress? Progress()
    {
        var count = 0;
        var waiting = Pending?.Outcome.HasValue == true;
        var active = waiting;
        foreach (var state in States)
        {
            count = Math.Max(count, state.Buffer.Length);
            waiting |= state.Matched > 0;
            active |= state.Active;
        }
        return active ? new(waiting ? ScannerStage.WaitingForTerminator : ScannerStage.Receiving,
            count, Origin.Id, Origin.Window) : null;
    }
}
