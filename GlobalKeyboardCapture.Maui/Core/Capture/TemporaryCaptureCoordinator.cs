using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class TemporaryCaptureCoordinator
{
    private readonly List<TemporaryCaptureLease> _leases = [];

    internal TemporaryCaptureLease? Acquire(KeyboardDeviceFilter? filter, TemporaryCapturePolicy policy, Action cancel)
    {
        List<TemporaryCaptureLease>? replaced = null;
        var lease = new TemporaryCaptureLease(this, filter, cancel);
        lock (_leases)
        {
            foreach (var existing in _leases)
            {
                if (policy == TemporaryCapturePolicy.RejectIfBusy) return null;
                if (!KeyboardFilterIntersection.TryMerge(existing.Filter, filter, out _)) continue;
                if (policy != TemporaryCapturePolicy.CancelPrevious) return null;
                (replaced ??= []).Add(existing);
            }
            if (replaced is not null)
                foreach (var prior in replaced) _leases.Remove(prior);
            _leases.Add(lease);
        }
        if (replaced is not null)
            foreach (var prior in replaced) prior.Cancel();
        return lease;
    }

    internal void Release(TemporaryCaptureLease lease)
    {
        lock (_leases) _leases.Remove(lease);
    }

    internal int Count { get { lock (_leases) return _leases.Count; } }
}
