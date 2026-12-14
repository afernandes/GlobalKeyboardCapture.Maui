using GlobalKeyboardCapture.Maui.Core.Execution;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed record HotkeyRegistration(long Id, Action? Action, Func<bool>? Enabled = null, AsyncHotkey? Async = null);
