using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Owns page registrations. Construct on the UI thread before first appearance or on an active page.</summary>
public sealed class KeyboardPageScope : IDisposable
{
    private readonly Page _page;
    private readonly IKeyboardCaptureScope _scope;
    private bool _visible;
    private bool _enabled = true;
    private bool _unloaded;
    private readonly List<VisualElement> _editors = [];
    private bool _disposed;

    /// <summary>Binds capture to page visibility and optionally to an already attached window.</summary>
    public KeyboardPageScope(IKeyHandlerService service, Page page, string? name = null, bool isolateWindow = false)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(page);
        _page = page;
        _visible = page.IsLoaded && page.IsVisible;
        _scope = isolateWindow
            ? service.CreateScope(ForWindow(page.Window), name, _visible)
            : service.CreateScope(name, _visible);
        page.Appearing += Appearing;
        page.Disappearing += Disappearing;
        page.Loaded += Loaded;
        page.Unloaded += Unloaded;
    }

    /// <summary>Returns a routing filter for a connected MAUI window on Windows or Android.</summary>
    public static KeyboardDeviceFilter ForWindow(Window? window)
    {
#if WINDOWS || ANDROID
        var native = window?.Handler?.PlatformView
            ?? throw new InvalidOperationException("The window must have a native handler.");
        return new KeyboardDeviceFilter { WindowId = KeyboardWindowIdentity.Get(native) };
#else
        throw new PlatformNotSupportedException("This keyboard source is application-wide.");
#endif
    }

    /// <summary>Registers a handler for the visible lifetime of the page.</summary>
    public IDisposable RegisterHandler(IKeyHandler handler, int priority = 0) =>
        _scope.RegisterHandler(handler, priority);

    /// <summary>Pauses this scope while any explicitly selected editor has focus, including on Apple.</summary>
    public void IgnoreWhileFocused(VisualElement editor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(editor);
        if (_editors.Contains(editor)) return;
        _editors.Add(editor);
        editor.Focused += FocusChanged;
        editor.Unfocused += FocusChanged;
        Refresh();
    }

    /// <summary>Controls participation without overriding visibility or focus restrictions.</summary>
    public bool IsEnabled
    {
        get => _scope.IsEnabled;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _enabled = value;
            Refresh();
        }
    }

    private void FocusChanged(object? sender, FocusEventArgs args) => Refresh();

    private void Refresh()
    {
        if (_disposed) return;
        var active = _enabled && !_unloaded && _visible && !_editors.Exists(static editor => editor.IsFocused);
        if (_scope.IsEnabled != active) _scope.IsEnabled = active;
    }

    private void Loaded(object? sender, EventArgs args)
    {
        _unloaded = false;
        Refresh();
    }

    private void Unloaded(object? sender, EventArgs args)
    {
        _unloaded = true;
        Refresh();
    }

    private void Appearing(object? sender, EventArgs args)
    {
        _visible = true;
        Refresh();
    }

    private void Disappearing(object? sender, EventArgs args)
    {
        _visible = false;
        Refresh();
    }

    /// <summary>Removes lifecycle subscriptions and registrations. The caller owns handler instances.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _page.Appearing -= Appearing;
        _page.Disappearing -= Disappearing;
        _page.Loaded -= Loaded;
        _page.Unloaded -= Unloaded;
        foreach (var editor in _editors)
        {
            editor.Focused -= FocusChanged;
            editor.Unfocused -= FocusChanged;
        }
        _editors.Clear();
        _scope.Dispose();
    }
}
