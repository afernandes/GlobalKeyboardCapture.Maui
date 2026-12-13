using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>A gesture optionally constrained to a physical location. Null matches any location.</summary>
public readonly record struct KeyBinding
{
    /// <summary>Creates a validated binding without changing gesture serialization.</summary>
    public KeyBinding(KeyGesture gesture, KeyLocation? location = null)
    {
        if (gesture.Key == KeyboardKey.None) throw new ArgumentException("A binding requires a gesture.", nameof(gesture));
        if (location.HasValue && !Enum.IsDefined(location.Value)) throw new ArgumentOutOfRangeException(nameof(location));
        Gesture = gesture;
        Location = location;
    }
    /// <summary>Gets the canonical gesture.</summary>
    public KeyGesture Gesture { get; }
    /// <summary>Gets the optional physical location.</summary>
    public KeyLocation? Location { get; }
    /// <summary>Checks whether two bindings can match the same event.</summary>
    public bool Overlaps(KeyBinding other) => Gesture == other.Gesture &&
        (!Location.HasValue || !other.Location.HasValue || Location == other.Location);
}
