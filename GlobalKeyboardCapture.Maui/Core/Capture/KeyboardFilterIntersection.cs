using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal static class KeyboardFilterIntersection
{
    internal static bool TryMerge(KeyboardDeviceFilter? a, KeyboardDeviceFilter? b, out KeyboardDeviceFilter result)
    {
        result = a ?? b ?? new();
        if (a is null || b is null) return true;
        if (!Compatible(a, b)) return false;
        result = new(a.DeviceId ?? b.DeviceId, a.IsVirtual ?? b.IsVirtual, a.IsExternal ?? b.IsExternal,
            a.Descriptor ?? b.Descriptor, a.Platform ?? b.Platform)
        { WindowId = a.WindowId ?? b.WindowId };
        return true;
    }

    internal static bool Compatible(KeyboardDeviceFilter a, KeyboardDeviceFilter b) =>
        !(Different(a.DeviceId, b.DeviceId) || Different(a.Platform, b.Platform) ||
            Different(a.IsExternal, b.IsExternal) || Different(a.IsVirtual, b.IsVirtual) ||
            Different(a.WindowId, b.WindowId) || a.Descriptor is not null && b.Descriptor is not null &&
            !StringComparer.OrdinalIgnoreCase.Equals(a.Descriptor, b.Descriptor));

    internal static bool TryResolve(HandlerRegistration registration, out KeyboardDeviceFilter filter)
    {
        filter = registration.DeviceFilter ?? new();
        for (var scope = registration.Scope; scope is not null; scope = scope.Parent)
            if (!TryMerge(filter, scope.DeviceFilter, out filter)) return false;
        return true;
    }

    private static bool Different<T>(T? a, T? b) where T : struct =>
        a.HasValue && b.HasValue && !EqualityComparer<T>.Default.Equals(a.Value, b.Value);
}
