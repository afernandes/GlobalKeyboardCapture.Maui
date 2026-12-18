using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class ScannerSelection
{
    private readonly KeyboardDeviceFilter[] _sources;
    internal long? WindowId { get; }

    internal ScannerSelection(KeyboardDeviceFilter filter, IKeyboardCaptureScope? scope, ProfileSnapshot[] profiles)
    {
        for (var current = scope; current is not null; current = (current as CaptureScope)?.Parent)
            if (!KeyboardFilterIntersection.TryMerge(filter, current.DeviceFilter, out filter))
                throw new ArgumentException("Conflicting scope and scanner filters.", nameof(filter));
        WindowId = filter.WindowId;
        var id = filter.DeviceId;
        var descriptor = filter.Descriptor;
        var external = filter.IsExternal;
        var virtualDevice = filter.IsVirtual;
        _sources = profiles
            .Where(p => (!id.HasValue || !p.DeviceId.HasValue || id == p.DeviceId)
                && Compatible(descriptor, p.DeviceDescriptor))
            .Select(p => new KeyboardDeviceFilter(id ?? p.DeviceId, virtualDevice, external,
                descriptor ?? p.DeviceDescriptor))
            .ToArray();
        if (_sources.Length == 0)
            throw new ArgumentException("No scanner profile matches the requested device.", nameof(filter));
    }

    internal bool IsLastDevice(KeyboardDeviceInfo removed, IReadOnlyList<KeyboardDeviceInfo> remaining)
    {
        if (_sources.Any(s => s.DeviceId is null && s.Descriptor is null)) return false;
        bool Matches(KeyboardDeviceInfo d) => _sources.Any(s => s.Matches(new KeyEventArgs { Device = d }));
        return Matches(removed) && !remaining.Any(d => d != removed && Matches(d));
    }

    private static bool Compatible(string? left, string? right) =>
        left is null || right is null || string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
