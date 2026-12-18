namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Static routing explanation.</summary>
public enum KeyboardRouteReason
{
    /// <summary>Eligible subject to dynamic predicates and earlier consumption.</summary>
    Conditional,
    /// <summary>Capture or scope inactive.</summary>
    Inactive,
    /// <summary>Focus is excluded.</summary>
    FocusExcluded,
    /// <summary>Repeat or key-up policy excludes this event.</summary>
    EventExcluded,
    /// <summary>Source filters do not match.</summary>
    SourceMismatch,
    /// <summary>Exclusive or bubbling scope excludes this registration.</summary>
    OutsideRoute,
    /// <summary>No overlapping shortcut or sequence prefix.</summary>
    Unbound,
    /// <summary>Custom behavior is not evaluated.</summary>
    UnknownHandler
}
