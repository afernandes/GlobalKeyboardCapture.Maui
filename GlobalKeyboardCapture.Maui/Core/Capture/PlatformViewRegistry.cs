using GlobalKeyboardCapture.Maui.Core.Execution;
using Microsoft.Extensions.Logging;

namespace GlobalKeyboardCapture.Maui.Core.Services;

// Access is serialized with handler registration. Apple events share one lifetime
// until the last view closes. Identified windows have independent lifetimes.
internal sealed class PlatformViewRegistry(ILogger<KeyHandlerService> logger)
{
    private readonly Dictionary<object, PlatformViewRegistration> _views = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<long, CancellationTokenSource> _windows = [];
    private CancellationTokenSource? _application;
    private bool _attachedOnce;

    internal int Count => _views.Count;
    internal Dictionary<object, PlatformViewRegistration>.ValueCollection Values => _views.Values;

    internal bool TryGetValue(object view,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out PlatformViewRegistration? registration) =>
        _views.TryGetValue(view, out registration);

    internal void Add(object view, PlatformViewRegistration registration)
    {
        _views.Add(view, registration);
        _windows.Add(KeyboardWindowIdentity.Get(view), new CancellationTokenSource());
        _application ??= new CancellationTokenSource();
        _attachedOnce = true;
    }

    internal CancellationToken Lifetime(long id)
    {
        if (!_attachedOnce) return default;
        if (id == 0) return _application?.Token ?? new CancellationToken(true);
        return _windows.TryGetValue(id, out var source) ? source.Token : new CancellationToken(true);
    }

    internal bool Remove(object view)
    {
        if (!_views.Remove(view)) return false;
        if (_windows.Remove(KeyboardWindowIdentity.Get(view), out var window))
            _ = EndAsync(window);
        if (_views.Count == 0 && _application is { } application)
        {
            _application = null;
            _ = EndAsync(application);
        }
        return true;
    }

    internal void Clear()
    {
        foreach (var view in _views.Keys.ToArray()) Remove(view);
    }

    private async Task EndAsync(CancellationTokenSource source)
    {
        try { await source.CancelAsync().ConfigureAwait(false); }
        catch (Exception error) { logger.LogError(error, "Window input cancellation failed"); }
        finally { source.Dispose(); }
    }
}
