using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GlobalKeyboardCapture.Maui.Xaml;

internal sealed class PageKeyboardBindings : ObservableCollection<KeyboardBinding>
{
    private readonly Page _page;
    private readonly Dictionary<KeyboardBinding, int> _observed = [];
    private readonly Dictionary<KeyboardBinding, PageShortcut> _active = [];
    private IKeyboardCaptureScope? _scope;
    private IKeyboardShortcutService? _shortcuts;
    private IServiceProvider? _services;
    private bool _visible;
    private bool _updating;

    internal PageKeyboardBindings(Page page)
    {
        _page = page;
        _visible = page.IsLoaded && page.IsVisible;
        page.BindingContextChanged += Refresh;
        page.Appearing += Appearing;
        page.Disappearing += Disappearing;
        page.Unloaded += Unloaded;
        page.Loaded += Refresh;
        page.HandlerChanged += Refresh;
        page.PropertyChanged += PageChanged;
        CollectionChanged += CollectionUpdated;
    }

    private void Appearing(object? sender, EventArgs args)
    {
        _visible = true;
        Refresh(sender, args);
    }

    private void Disappearing(object? sender, EventArgs args)
    {
        _visible = false;
        Unloaded(sender, args);
    }

    private void Unloaded(object? sender, EventArgs args)
    {
        if (_shortcuts is not null) _shortcuts.Changed -= Remapped;
        _shortcuts = null;
        _services = null;
        _scope?.Dispose();
        foreach (var item in _active.Values) item.Dispose();
        _active.Clear();
        _scope = null;
    }

    private void PageChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(Page.Window) or nameof(Page.IsVisible)) Refresh(sender, args);
    }

    private void Remapped(object? sender, EventArgs args)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (!ReferenceEquals(sender, _shortcuts)) return;
            foreach (var item in _observed.Keys)
                if (!string.IsNullOrEmpty(item.ShortcutId) &&
                    (args is not ShortcutChanges changes || changes.Ids.Contains(item.ShortcutId))) Update(item);
        });
    }

    private void Changed(object? sender, PropertyChangedEventArgs args)
    {
        if (!_updating && sender is KeyboardBinding item && args.PropertyName is
            nameof(KeyboardBinding.Command) or nameof(KeyboardBinding.CommandParameter)
            or nameof(KeyboardBinding.Gesture) or nameof(KeyboardBinding.Priority)
            or nameof(KeyboardBinding.RoutingMode) or nameof(KeyboardBinding.ShortcutId))
            Update(item);
    }

    private void RemoveBinding(KeyboardBinding item)
    {
        if (_active.Remove(item, out var current)) current.Dispose();
    }

    private void Update(KeyboardBinding item)
    {
        if (_scope is null || _services is null) return;
        if (item.Command is not { } command)
        {
            RemoveBinding(item);
            return;
        }

        KeyboardDeviceFilter? filter = null;
#if WINDOWS || ANDROID
        if (item.RoutingMode != KeyboardRoutingMode.Application)
        {
            if (_page.Window?.Handler?.PlatformView is null)
            {
                RemoveBinding(item);
                return;
            }
            filter = KeyboardPageScope.ForWindow(_page.Window);
        }
#else
        if (item.RoutingMode == KeyboardRoutingMode.Window)
        {
            RemoveBinding(item);
            return;
        }
#endif
        _active.TryGetValue(item, out var current);
        if (current is not null && !current.Matches(item.Priority, filter?.WindowId))
        {
            RemoveBinding(item);
            current = null;
        }
        KeyGesture gesture;
        if (!string.IsNullOrEmpty(item.ShortcutId))
        {
            if (!_shortcuts!.TryGetGesture(item.ShortcutId, out gesture))
            {
                RemoveBinding(item);
                return;
            }
        }
        else if (string.IsNullOrEmpty(item.Gesture))
        {
            RemoveBinding(item);
            return;
        }
        else if (!KeyGesture.TryParse(item.Gesture, out gesture))
        {
            // A transient edit must never keep a command from another binding context alive.
            if (current is not null && !current.HasTarget(command, item.CommandParameter))
                RemoveBinding(item);
            System.Diagnostics.Debug.WriteLine("Invalid keyboard gesture.");
            return;
        }

        if (current is null)
        {
            var handler = _services.GetRequiredService<KeyboardHandlerFactory>().CreateHotkeyHandler();
            var token = filter is null ? _scope.RegisterHandler(handler, item.Priority)
                : _scope.RegisterHandler(handler, filter, item.Priority);
            current = new PageShortcut(handler, token, item.Priority, filter?.WindowId);
            _active.Add(item, current);
        }
        current.Update(gesture, command, item.CommandParameter, item.ShortcutId);
    }

    private void Forget(KeyboardBinding item)
    {
        item.PropertyChanged -= Changed;
        RemoveBinding(item);
        BindableObject.SetInheritedBindingContext(item, null);
    }

    private void CollectionUpdated(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (args.Action == NotifyCollectionChangedAction.Move) return;
        if (args.Action == NotifyCollectionChangedAction.Reset)
        {
            foreach (var item in _observed.Keys) Forget(item);
            _observed.Clear();
        }
        if (args.OldItems is not null)
        {
            foreach (KeyboardBinding item in args.OldItems)
            {
                if (--_observed[item] != 0) continue;
                _observed.Remove(item);
                Forget(item);
            }
        }
        if (args.NewItems is not null)
        {
            foreach (KeyboardBinding item in args.NewItems)
            {
                var count = _observed.GetValueOrDefault(item);
                _observed[item] = count + 1;
                if (count > 0) continue;
                BindableObject.SetInheritedBindingContext(item, _page.BindingContext);
                item.PropertyChanged += Changed;
                Update(item);
            }
        }
        if (Count == 0 || _scope is null) Refresh(sender, args);
    }

    private void Refresh(object? sender, EventArgs args)
    {
        if (_updating) return;
        _updating = true;
        try
        {
            foreach (var item in _observed.Keys)
                BindableObject.SetInheritedBindingContext(item, _page.BindingContext);

            var services = _page.Handler?.MauiContext?.Services;
            if (!_visible || !_page.IsVisible || !_page.IsLoaded || Count == 0 || services is null)
            {
                Unloaded(sender, args);
                return;
            }

            if (!ReferenceEquals(services, _services))
            {
                Unloaded(sender, args);
                _shortcuts = services.GetRequiredService<IKeyboardShortcutService>();
                _scope = services.GetRequiredService<IKeyHandlerService>().CreateScope("XAML", false);
                _services = services;
                _shortcuts.Changed += Remapped;
            }
            foreach (var item in this) Update(item);
            _scope!.IsEnabled = true;
        }
        finally { _updating = false; }
    }
}
