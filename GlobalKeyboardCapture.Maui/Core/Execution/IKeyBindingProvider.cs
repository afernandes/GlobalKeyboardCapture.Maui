namespace GlobalKeyboardCapture.Maui.Core.Execution;

/// <summary>Exposes detached command bindings for conflict inspection outside native dispatch.</summary>
public interface IKeyBindingProvider
{
    /// <summary>Gets registered gesture/location bindings.</summary>
    IReadOnlyList<KeyBinding> RegisteredBindings { get; }
}
