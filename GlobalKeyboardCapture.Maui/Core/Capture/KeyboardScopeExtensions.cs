using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Creates nested scopes without expanding third-party interface contracts.</summary>
public static class KeyboardScopeExtensions
{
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
