using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Collects handlers before a single snapshot publication.</summary>
public sealed class KeyboardRegistrationBatch
{
    internal KeyboardRegistrationBatch() { }

    internal List<(IKeyHandler Handler, int Priority, KeyboardDeviceFilter? Filter)> Items { get; } = [];

    /// <summary>Appends a handler in registration order. Existing registrations keep their original owner.</summary>
    public void Add(IKeyHandler handler, int priority = 0, KeyboardDeviceFilter? filter = null)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Items.Add((handler, priority, filter));
    }
}
