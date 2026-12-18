namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Static eligibility of one registration. A command can still decline or consume input.</summary>
/// <param name="RegistrationId">Service-local registration.</param>
/// <param name="Scope">Scope name, if present.</param>
/// <param name="Priority">Priority within a routing level.</param>
/// <param name="Level">Zero-based propagation level, or -1 outside the route.</param>
/// <param name="Reason">Eligibility or cause of exclusion.</param>
public sealed record KeyboardRouteDecision(long RegistrationId, string? Scope, int Priority, int Level, KeyboardRouteReason Reason);
