namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Relationship between potentially competing commands.</summary>
public enum KeyboardConflictKind
{
    /// <summary>Same binding and source criteria.</summary>
    Exact,
    /// <summary>Source or location constraints partially overlap.</summary>
    PartialOverlap,
    /// <summary>A higher priority command can consume input first under StopOnHandled.</summary>
    Shadowed,
    /// <summary>At least one candidate is a sequence prefix.</summary>
    SequencePrefix,
    /// <summary>Runtime routing depends on the active scope.</summary>
    ContextDependent,
    /// <summary>Source filters exclude concurrent activation.</summary>
    Disjoint,
    /// <summary>Two sequences begin alike but neither is a prefix of the other.</summary>
    SharedPrefix,
    /// <summary>Two sequences have the same complete gesture path.</summary>
    IdenticalSequence
}
