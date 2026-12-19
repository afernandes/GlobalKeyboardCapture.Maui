using System.Windows.Input;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;

namespace GlobalKeyboardCapture.Maui.Xaml;

internal sealed class PageShortcut(HotkeyHandler handler, IDisposable registration, int priority, long? windowId) : IDisposable
{
    private IDisposable? _binding;
    private KeyGesture _gesture;
    private ICommand? _command;
    private object? _parameter;

    internal bool Matches(int requestedPriority, long? requestedWindow) =>
        priority == requestedPriority && windowId == requestedWindow;

    internal bool HasTarget(ICommand command, object? parameter) =>
        ReferenceEquals(_command, command) && ReferenceEquals(_parameter, parameter);

    internal void Update(KeyGesture gesture, ICommand command, object? parameter, string? shortcutId)
    {
        handler.ShortcutId = shortcutId;
        if (gesture == _gesture && HasTarget(command, parameter)) return;
        var next = handler.RegisterCommand(gesture.ToString(), command, parameter);
        _binding?.Dispose();
        _binding = next;
        _gesture = gesture;
        _command = command;
        _parameter = parameter;
    }

    public void Dispose()
    {
        registration.Dispose();
        _binding?.Dispose();
    }
}
