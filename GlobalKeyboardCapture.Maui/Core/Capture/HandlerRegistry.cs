using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

// The service holds the registry lock for writes. Published arrays are never modified.
internal sealed class HandlerRegistry
{
    private readonly List<HandlerRegistration> _handlers = new(8);
    private long _nextRegistrationId;

    internal HandlerRegistration[] Snapshot { get; private set; } = [];

    internal HandlerRegistration? Find(long id) => _handlers.Find(item => item.Id == id);

    internal HandlerRegistration GetOrAdd(IKeyHandler handler, int priority, CaptureScope? scope,
        KeyboardDeviceFilter? deviceFilter, out bool added)
    {
        var existing = _handlers.Find(registration =>
            ReferenceEquals(registration.Handler, handler)
            && ReferenceEquals(registration.Scope, scope)
            && Equivalent(registration.DeviceFilter, deviceFilter));
        added = existing is null;
        if (existing is not null)
            return existing;

        var registration = new HandlerRegistration(
            ++_nextRegistrationId,
            handler,
            priority,
            scope,
            deviceFilter);
        var insertionIndex = _handlers.FindIndex(item => item.Priority < priority);
        if (insertionIndex < 0)
            _handlers.Add(registration);
        else
            _handlers.Insert(insertionIndex, registration);

        Snapshot = _handlers.ToArray();
        return registration;
    }

    private static bool Equivalent(KeyboardDeviceFilter? left, KeyboardDeviceFilter? right) =>
        ReferenceEquals(left, right)
        || left?.DeviceId == right?.DeviceId && left?.WindowId == right?.WindowId
        && left?.Platform == right?.Platform && left?.IsVirtual == right?.IsVirtual
        && left?.IsExternal == right?.IsExternal
        && string.Equals(left?.Descriptor, right?.Descriptor, StringComparison.OrdinalIgnoreCase);

    internal void RemoveInactive()
    {
        _handlers.RemoveAll(static registration => !registration.Active);
        Snapshot = _handlers.ToArray();
    }
}
