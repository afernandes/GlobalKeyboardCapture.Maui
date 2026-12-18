using System.Windows.Input;

namespace GlobalKeyboardCapture.Maui.Xaml;

/// <summary>One declarative page shortcut. Bind commands using the page's data type.</summary>
public sealed class KeyboardBinding : BindableObject
{
    /// <summary>Identifies the routing mode property.</summary>
    public static readonly BindableProperty RoutingModeProperty =
        BindableProperty.Create(nameof(RoutingMode), typeof(KeyboardRoutingMode), typeof(KeyboardBinding), KeyboardRoutingMode.Automatic);

    /// <summary>Controls which window can trigger this binding.</summary>
    public KeyboardRoutingMode RoutingMode
    {
        get => (KeyboardRoutingMode)GetValue(RoutingModeProperty);
        set => SetValue(RoutingModeProperty, value);
    }

    /// <summary>Identifies the application shortcut identifier property.</summary>
    public static readonly BindableProperty ShortcutIdProperty =
        BindableProperty.Create(nameof(ShortcutId), typeof(string), typeof(KeyboardBinding));

    /// <summary>Optional remappable shortcut identifier. Takes precedence over Gesture.</summary>
    public string? ShortcutId
    {
        get => (string?)GetValue(ShortcutIdProperty);
        set => SetValue(ShortcutIdProperty, value);
    }

    /// <summary>Identifies the gesture property.</summary>
    public static readonly BindableProperty GestureProperty =
        BindableProperty.Create(nameof(Gesture), typeof(string), typeof(KeyboardBinding), string.Empty);

    /// <summary>Identifies the command property.</summary>
    public static readonly BindableProperty CommandProperty =
        BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(KeyboardBinding));

    /// <summary>Identifies the command parameter property.</summary>
    public static readonly BindableProperty CommandParameterProperty =
        BindableProperty.Create(nameof(CommandParameter), typeof(object), typeof(KeyboardBinding));

    /// <summary>Identifies the priority property.</summary>
    public static readonly BindableProperty PriorityProperty =
        BindableProperty.Create(nameof(Priority), typeof(int), typeof(KeyboardBinding), 0);

    /// <summary>Gets or sets a gesture such as Ctrl+S.</summary>
    public string Gesture
    {
        get => (string)GetValue(GestureProperty);
        set => SetValue(GestureProperty, value);
    }

    /// <summary>Gets or sets the command, evaluated through CanExecute.</summary>
    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    /// <summary>Gets or sets the argument passed to the command.</summary>
    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    /// <summary>Gets or sets dispatch priority. Higher values run first.</summary>
    public int Priority
    {
        get => (int)GetValue(PriorityProperty);
        set => SetValue(PriorityProperty, value);
    }
}
