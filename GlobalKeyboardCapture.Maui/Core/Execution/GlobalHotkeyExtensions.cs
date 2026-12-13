using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Asynchronous registration on an explicitly selected window dispatcher.</summary>
public static class GlobalHotkeyExtensions
{
    /// <summary>Registers on the owner UI context without synchronously blocking either thread.</summary>
    public static Task<IDisposable> RegisterHotkeyAsync(this IGlobalHotkeyService service,
        KeyGesture gesture, Action action, IKeyboardDispatcher dispatcher, bool suppressRepeat = true)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(dispatcher);
        var completion = new TaskCompletionSource<IDisposable>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            dispatcher.Dispatch(() =>
            {
                try { completion.TrySetResult(service.RegisterHotkey(gesture, action, suppressRepeat)); }
                catch (Exception exception) { completion.TrySetException(exception); }
            });
        }
        catch (Exception exception) { completion.TrySetException(exception); }
        return completion.Task;
    }
}
