using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using Microsoft.Extensions.Logging;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class InputInterruptionCoordinator(ILogger logger)
{
    internal void Reset(HandlerRegistration registration, InputResetReason reason,
        Func<KeyEventArgs, bool>? changed = null)
    {
        if (reason != InputResetReason.RouteChanged) registration.Queue?.Reset();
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
