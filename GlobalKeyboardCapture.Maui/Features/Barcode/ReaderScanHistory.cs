using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

// A reader accepts one operation at a time. Clearing can race with a delivery.
internal sealed class ReaderScanHistory
{
    private readonly Dictionary<KeyboardSourceId, DuplicateScanHistory> _sources = [];

    internal DuplicateScanHistory? Get(KeyboardSourceId source, ProfileSnapshot profile, TimeProvider clock)
    {
        lock (_sources)
        {
            if (_sources.TryGetValue(source, out var current)) return current;
            if (_sources.Count >= 64)
            {
                var now = clock.GetTimestamp();
                foreach (var item in _sources)
                    if (!item.Value.Recent(now)) _sources.Remove(item.Key);
                if (_sources.Count >= 64) return null;
            }
            return _sources[source] = new(clock, profile.Duplicates, profile.RepeatWindow);
        }
    }

    internal void Disconnect(KeyboardDeviceInfo device)
    {
        lock (_sources)
            foreach (var source in _sources.Keys)
                if (source.Id == device.Id && source.Connection == device.ConnectionId)
                    _sources.Remove(source);
    }

    internal void Clear()
    {
        lock (_sources)
            foreach (var history in _sources.Values) history.Clear();
    }
}
