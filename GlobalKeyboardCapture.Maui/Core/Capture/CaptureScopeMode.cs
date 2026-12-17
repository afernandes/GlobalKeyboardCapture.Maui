namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Routing mode for a nested keyboard scope.</summary>
public enum CaptureScopeMode
{
    /// <summary>Participates in the parent's priority-ordered dispatch.</summary>
    Shared,
    /// <summary>Only this subtree receives matching input while enabled.</summary>
    Exclusive,
    /// <summary>Dispatch to this subtree first, then to ancestors for unhandled input.</summary>
    Bubble,
    /// <summary>Starts disabled and participates as shared after explicit activation.</summary>
    Disabled
}
