using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Creates nested scopes without expanding third-party interface contracts.</summary>
public static class KeyboardScopeExtensions
{
    /// <summary>Registers a batch on a built-in scope. Disposing removes only registrations added by this call.</summary>
    public static IDisposable RegisterHandlers(this IKeyboardCaptureScope scope, Action<KeyboardRegistrationBatch> configure)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(configure);
        if (scope is not CaptureScope builtIn) throw new NotSupportedException("Batch registration requires the built-in service.");
        var batch = new KeyboardRegistrationBatch();
        configure(batch);
        return builtIn.RegisterBatch(batch);
    }

    /// <summary>Creates a child that inherits the parent lifetime, enablement and filter.</summary>
    public static IKeyboardCaptureScope CreateChildScope(this IKeyboardCaptureScope parent,
        string name, CaptureScopeMode mode = CaptureScopeMode.Shared, KeyboardDeviceFilter? filter = null)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        if (parent is not CaptureScope scope)
            throw new NotSupportedException("Child scopes require the built-in capture service.");
        return scope.CreateChild(name, mode, filter);
    }
}
