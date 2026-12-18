using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using Microsoft.Extensions.Logging;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class InputInterruptionCoordinator(ILogger logger, Action<InputResetReason>? observe = null)
{
    internal void Exclude(HandlerRegistration[] registrations, KeyEventArgs key)
    {
        var source = KeyboardSourceId.From(key);
        foreach (var entry in registrations)
            if (entry.Active && entry.Scope is not { IsEnabled: false } && entry.Scope?.Matches(key) != false &&
                entry.DeviceFilter?.Matches(key) != false && entry.Handler is IContextualResettableKeyHandler)
                Reset(entry, InputResetReason.FocusChanged, candidate => KeyboardSourceId.From(candidate) == source);
    }

    internal void Reset(HandlerRegistration registration, InputResetReason reason,
        Func<KeyEventArgs, bool>? changed = null)
    {
        observe?.Invoke(reason);
        if (reason is InputResetReason.Suspension or InputResetReason.Removal or InputResetReason.ScopeDisabled)
            registration.Queue?.Reset();
        try
        {
            if (registration.Handler is IContextualResettableKeyHandler contextual)
                contextual.ResetInput(new KeyboardInputContext(registration, reason, changed));
            else if (reason != InputResetReason.RouteChanged && registration.Handler is IResettableKeyHandler legacy)
                legacy.ResetInput();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Input reset failed");
        }
    }
}
