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
        var id = filter.DeviceId;
        var descriptor = filter.Descriptor;
        var external = filter.IsExternal;
        var virtualDevice = filter.IsVirtual;
        var platform = filter.Platform;
        WindowId = filter.WindowId;
        for (var current = scope; current is not null; current = (current as CaptureScope)?.Parent)
        {
            if (current.DeviceFilter is not { } inherited) continue;
            id = Merge(id, inherited.DeviceId);
            WindowId = Merge(WindowId, inherited.WindowId);
            external = Merge(external, inherited.IsExternal);
            virtualDevice = Merge(virtualDevice, inherited.IsVirtual);
            platform = Merge(platform, inherited.Platform);
            if (!Compatible(descriptor, inherited.Descriptor))
                throw new ArgumentException("Conflicting device descriptors.", nameof(filter));
            descriptor ??= inherited.Descriptor;
        }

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

    private static T? Merge<T>(T? left, T? right) where T : struct
    {
        if (left.HasValue && right.HasValue && !EqualityComparer<T?>.Default.Equals(left, right))
            throw new ArgumentException("Conflicting scope and scanner filters.");
        return left ?? right;
    }
}
