using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Describes the affected registration and source boundary during a reset.</summary>
public sealed class KeyboardInputContext
{
    private readonly KeyboardDeviceFilter[] _filters;
    private readonly Func<KeyEventArgs, bool>? _changed;

    internal KeyboardInputContext(HandlerRegistration registration, InputResetReason reason,
        Func<KeyEventArgs, bool>? changed)
    {
        RegistrationId = registration.Id;
        Reason = reason;
        _changed = changed;
        var filters = new List<KeyboardDeviceFilter>();
        if (registration.DeviceFilter is { } filter) filters.Add(filter);
        for (var scope = registration.Scope; scope is not null; scope = scope.Parent)
            if (scope.DeviceFilter is { } inherited) filters.Add(inherited);
        _filters = filters.ToArray();
    }

    /// <summary>Gets the service-local registration being reset.</summary>
    public long RegistrationId { get; }
    /// <summary>Gets the cause of interruption.</summary>
    public InputResetReason Reason { get; }

    /// <summary>Checks whether a source was affected by the change.</summary>
    public bool Matches(KeyEventArgs source)
    {
        ArgumentNullException.ThrowIfNull(source);
        foreach (var filter in _filters)
            if (!filter.Matches(source)) return false;
        return _changed?.Invoke(source) ?? true;
    }
}
