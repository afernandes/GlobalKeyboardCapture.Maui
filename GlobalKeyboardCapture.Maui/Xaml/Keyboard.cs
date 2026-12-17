using System.Collections.ObjectModel;

namespace GlobalKeyboardCapture.Maui.Xaml;

/// <summary>Declares keyboard bindings on a MAUI page.</summary>
public static class Keyboard
{
    /// <summary>Identifies the page's shortcut collection.</summary>
    public static readonly BindableProperty BindingsProperty = BindableProperty.CreateAttached(
        "Bindings", typeof(ObservableCollection<KeyboardBinding>), typeof(Keyboard), null,
        defaultValueCreator: owner => new PageKeyboardBindings((Page)owner));

    /// <summary>Returns the live collection. Clear it to release all registrations.</summary>
    public static ObservableCollection<KeyboardBinding> GetBindings(Page page) =>
        (ObservableCollection<KeyboardBinding>)page.GetValue(BindingsProperty);
}
