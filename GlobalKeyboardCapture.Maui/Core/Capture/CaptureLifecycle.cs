using GlobalKeyboardCapture.Maui.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace GlobalKeyboardCapture.Maui.Core.Services;

// Serialized by the owning service together with dispatch snapshots.
internal sealed class CaptureLifecycle(IPlatformKeyHandler adapter, ILogger<KeyHandlerService> logger)
{
    private readonly PlatformViewRegistry _views = new(logger);
    private long _nextId;
    internal int Count => _views.Count;
    internal CancellationToken Lifetime(long id) => _views.Lifetime(id);
    internal void Clear() => _views.Clear();

    internal long Attach(object view, bool permanent)
    {
        if (_views.TryGetValue(view, out var existing))
        {
            if (permanent) existing.IsPermanent = true;
            else existing.LeaseCount++;
            return existing.Id;
        }
        if (!adapter.SupportsMultiplePlatformViews && Count != 0)
        {
            foreach (var prior in _views.Values)
                TryDetach(prior.PlatformView);
            Clear();
        }
        try
        {
            adapter.Attach(view);
            var registration = new PlatformViewRegistration(++_nextId, view, permanent, permanent ? 0 : 1);
            _views.Add(view, registration);
            return registration.Id;
        }
        catch (Exception error)
        {
            logger.LogError(error, "Failed to attach platform handler");
            throw;
        }
    }

    internal bool Detach(object view)
    {
        if (!_views.Remove(view)) return false;
        try { adapter.Detach(view); }
        catch (Exception error)
        {
            logger.LogError(error, "Failed to detach platform handler");
            throw;
        }
        return true;
    }

    internal void Release(object view, long id)
    {
        if (!_views.TryGetValue(view, out var registration) || registration.Id != id) return;
        if (registration.LeaseCount > 0) registration.LeaseCount--;
        if (registration.IsPermanent || registration.LeaseCount > 0) return;
        _views.Remove(view);
        TryDetach(view);
    }

    private void TryDetach(object view)
    {
        try { adapter.Detach(view); }
        catch (Exception error) { logger.LogWarning(error, "Failed to release platform view"); }
    }
}
