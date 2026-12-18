using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Services;

// All mutations are serialized by the service. Published arrays represent enabled routes at publication time.
internal sealed class ScopeRouter
{
    private readonly List<CaptureScope> _routes = [];
    internal CaptureScope[] Snapshot { get; private set; } = [];

    internal void Add(CaptureScope scope)
    {
        if (scope.Mode is CaptureScopeMode.Exclusive or CaptureScopeMode.Bubble)
            _routes.Add(scope);
    }

    internal void Remove(CaptureScope scope) => _routes.Remove(scope);

    internal void Clear()
    {
        _routes.Clear();
        Snapshot = [];
    }

    internal Func<KeyEventArgs, bool>? Refresh()
    {
        if (_routes.Count == 0 && Snapshot.Length == 0) return null;
        var previous = Snapshot;
        var current = _routes.Where(scope => scope.IsEnabled).ToArray();
        if (previous.AsSpan().SequenceEqual(current)) return null;
        Snapshot = current;
        return key => KeyboardRoutingPlan.Select(previous, key, true) != KeyboardRoutingPlan.Select(current, key, true);
    }
}
