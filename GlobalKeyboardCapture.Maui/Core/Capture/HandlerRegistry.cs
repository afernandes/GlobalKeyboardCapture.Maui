using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

// The service holds the registry lock for writes. Published arrays are never modified.
internal sealed class HandlerRegistry
{
    private readonly List<HandlerRegistration> _handlers = new(8);
    private long _nextRegistrationId;

    internal HandlerRegistration[] Snapshot { get; private set; } = [];

    private Dictionary<int, HandlerRegistration[]>? _byDevice;
    private HandlerRegistration[] _unfiltered = [];

    internal HandlerRegistration[] Select(int? id)
    {
        if (_byDevice is null) return Snapshot;
        return id.HasValue && _byDevice.TryGetValue(id.Value, out var registrations)
            ? registrations : _unfiltered;
    }

    private void Publish()
    {
        Snapshot = _handlers.ToArray();
        _byDevice = null;
        _unfiltered = [];
        // Avoid rebuilding an index for small or predominantly generic lists.
        if (Snapshot.Length < 32) return;
        var ids = new HashSet<int>();
        var filtered = 0;
        foreach (var entry in Snapshot)
        {
            if (entry.DeviceFilter?.DeviceId is not int id) continue;
            filtered++;
            ids.Add(id);
            if (ids.Count > 16) return;
        }
        if (filtered * 2 < Snapshot.Length || ids.Count < 2) return;
        _unfiltered = Array.FindAll(Snapshot, static entry => entry.DeviceFilter?.DeviceId is null);
        _byDevice = new Dictionary<int, HandlerRegistration[]>(ids.Count);
        foreach (var id in ids)
            _byDevice[id] = Array.FindAll(Snapshot,
                entry => entry.DeviceFilter?.DeviceId is not int target || target == id);
    }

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

        Publish();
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
        Publish();
    }
}
