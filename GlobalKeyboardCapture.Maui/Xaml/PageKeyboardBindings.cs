using System.Collections.ObjectModel;
using System.ComponentModel;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace GlobalKeyboardCapture.Maui.Xaml;

internal sealed class PageKeyboardBindings : ObservableCollection<KeyboardBinding>
{
    private readonly Page _page;
    private readonly HashSet<KeyboardBinding> _observed = [];
    private IKeyboardCaptureScope? _scope;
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
        CollectionChanged += Refresh;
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
        _scope?.Dispose();
        _scope = null;
    }

    private void Changed(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(KeyboardBinding.Command) or nameof(KeyboardBinding.CommandParameter)
            or nameof(KeyboardBinding.Gesture) or nameof(KeyboardBinding.Priority))
            Refresh(sender, args);
    }

    private void Refresh(object? sender, EventArgs args)
    {
        if (_updating) return;
        _updating = true;
        try
        {
            Unloaded(sender, args);
            foreach (var item in _observed)
            {
                item.PropertyChanged -= Changed;
                if (!Contains(item)) BindableObject.SetInheritedBindingContext(item, null);
            }
            _observed.Clear();
            foreach (var item in this)
            {
                BindableObject.SetInheritedBindingContext(item, _page.BindingContext);
                if (_observed.Add(item)) item.PropertyChanged += Changed;
            }

            if (!_visible || !_page.IsLoaded || Count == 0 || _page.Handler?.MauiContext?.Services is not { } services)
                return;

            var factory = services.GetRequiredService<KeyboardHandlerFactory>();
            var scope = services.GetRequiredService<IKeyHandlerService>().CreateScope("XAML", false);
            try
            {
                foreach (var item in this)
                {
                    if (item.Command is not { } command || string.IsNullOrEmpty(item.Gesture)) continue;
                    var handler = factory.CreateHotkeyHandler();
                    handler.RegisterCommand(item.Gesture, command, item.CommandParameter);
                    scope.RegisterHandler(handler, item.Priority);
                }
                scope.IsEnabled = true;
                _scope = scope;
            }
            catch
            {
                scope.Dispose();
                throw;
            }
        }
        finally { _updating = false; }
    }
}
