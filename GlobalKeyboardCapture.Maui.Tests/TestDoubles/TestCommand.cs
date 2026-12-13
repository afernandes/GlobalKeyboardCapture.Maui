namespace GlobalKeyboardCapture.Maui.Tests.TestDoubles;

internal sealed class TestCommand : System.Windows.Input.ICommand
{
    public bool Enabled { get; set; }
    public object? Received { get; private set; }
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => Enabled;
    public void Execute(object? parameter)
    {
        Received = parameter;
        Enabled = false;
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
