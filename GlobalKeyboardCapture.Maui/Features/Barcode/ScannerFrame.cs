using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class ScannerFrame(ScannerState[] states, KeyboardSourceId origin)
{
    internal DuplicateScanHistory? History { get; init; }
    internal void Emit(BarcodeScanResult scan, long timestamp, ref ScanBatch batch, bool consume = true)
    {
        if (History is null) batch.Add(scan, consume);
        else History.Emit(scan, timestamp, ref batch, consume);
    }

    internal ScannerState[] States { get; } = states;
    internal KeyboardSourceId Origin { get; } = origin;
    internal PendingBoundary? Pending { get; private set; }

    internal void SetPending(PendingBoundary? next)
    {
        Pending?.Timer?.Dispose();
        Pending = next;
    }

    internal void ExpireCandidates(TimeProvider clock, long timestamp, bool observed, ref ScanBatch batch)
    {
        List<ScanRejection>? expired = null;
        var surviving = false;
        foreach (var state in States)
        {
            if (state.ResetIfExpired(clock, timestamp))
                BarcodeValidator.Reject(observed, ref expired, state.Profile.Name, ScanRejectionReason.Timeout, Origin.Window);
            else
                surviving |= state.Active;
        }
        batch.AddRejections(expired, surviving, States[0].Profile.Policy != Configuration.ScannerMatchPolicy.Independent);
    }

    internal void Reset()
    {
        SetPending(null);
        foreach (var state in States) state.Reset();
    }

    internal ScannerPhase Phase => Pending is null ? ScannerPhase.Receiving :
        Pending.Outcome.HasValue ? ScannerPhase.WaitingExtension : ScannerPhase.OptionalTerminator;

    internal ScannerProgress? Progress()
    {
        var count = 0;
        if (Phase == ScannerPhase.OptionalTerminator) return null;
        var waiting = Phase == ScannerPhase.WaitingExtension;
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
