using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal readonly record struct KeyboardRoutingPlan(CaptureScope? Exclusive, CaptureScope? Bubble)
{
    internal static KeyboardRoutingPlan Select(CaptureScope[] scopes, KeyEventArgs key, bool frozen = false)
    {
        CaptureScope? exclusive = null;
        CaptureScope? bubble = null;
        for (var i = scopes.Length - 1; i >= 0; i--)
        {
            var scope = scopes[i];
            if ((!frozen && !scope.IsEnabled) || !scope.Matches(key)) continue;
            if (scope.Mode == CaptureScopeMode.Exclusive)
            {
                exclusive = scope;
                break;
            }
        }
        for (var i = scopes.Length - 1; i >= 0; i--)
        {
            var scope = scopes[i];
            if (scope.Mode == CaptureScopeMode.Bubble && (frozen || scope.IsEnabled) && scope.Matches(key)
                && (exclusive is null || scope.IsWithin(exclusive)))
            {
                bubble = scope;
                break;
            }
        }
        return new KeyboardRoutingPlan(exclusive, bubble);
    }

    internal int Level(CaptureScope? candidate)
    {
        var depth = 0;
        for (var level = Bubble; ; level = level.Parent)
        {
            if (Allows(candidate, level)) return depth;
            if (level is null || level == Exclusive) return -1;
            depth++;
        }
    }

    internal bool Allows(CaptureScope? candidate, CaptureScope? level)
    {
        if (Exclusive is not null && candidate?.IsWithin(Exclusive) != true) return false;
        if (Bubble is null) return true;
        return level == Bubble ? candidate?.IsWithin(Bubble) == true : candidate == level;
    }
}
