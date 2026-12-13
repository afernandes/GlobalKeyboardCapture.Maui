using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Core.Execution;
using Microsoft.Extensions.Logging;

namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Creates caller-owned handlers without retaining disposable page handlers in the root DI container.</summary>
public sealed class KeyboardHandlerFactory(KeyHandlerOptions options, ILogger<KeyboardHandlerFactory> logger)
{
    /// <summary>Creates a scanner whose buffers and subscriptions belong to the caller.</summary>
    public BarcodeHandler CreateBarcodeHandler() => new(options) { Execution = CreateExecution() };
    /// <summary>Creates an independent set of page hotkeys.</summary>
    public HotkeyHandler CreateHotkeyHandler() => new() { Execution = CreateExecution() };
    /// <summary>Creates sequences whose timers must be canceled or disposed when the owner leaves.</summary>
    public KeySequenceHandler CreateSequenceHandler() => new(options.SequenceOverlapPolicy) { Execution = CreateExecution() };

    private KeyboardActionDispatcher CreateExecution()
    {
        var execution = new KeyboardActionDispatcher { EnableMetrics = options.EnableMetrics };
        execution.Failed += (_, error) => logger.LogError(error.Exception, "Keyboard callback failed: {Operation}", error.Operation);
        return execution;
    }
}
