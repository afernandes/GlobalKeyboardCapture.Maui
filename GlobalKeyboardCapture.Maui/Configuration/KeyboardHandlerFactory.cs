using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Handlers;
using Microsoft.Extensions.Logging;

namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Creates caller-owned handlers without retaining disposable page handlers in the root DI container.</summary>
public sealed class KeyboardHandlerFactory
{
    private readonly CaptureSettings _settings;
    private readonly ProfileSnapshot[] _profiles;
    private readonly ILogger<KeyboardHandlerFactory> _logger;

    /// <summary>Validates the options and captures the configuration for subsequent handlers.</summary>
    public KeyboardHandlerFactory(KeyHandlerOptions options, ILogger<KeyboardHandlerFactory> logger)
        : this(options.Snapshot(), ProfileSnapshot.Compile(options), logger)
    {
    }

    internal KeyboardHandlerFactory(
        CaptureSettings settings,
        ProfileSnapshot[] profiles,
        ILogger<KeyboardHandlerFactory> logger)
    {
        _settings = settings;
        _profiles = profiles;
        _logger = logger;
    }

    /// <summary>Creates a scanner whose buffers and subscriptions belong to the caller.</summary>
    public BarcodeHandler CreateBarcodeHandler() => new(_profiles, null) { Execution = CreateExecution() };
    /// <summary>Creates an independent set of page hotkeys.</summary>
    public HotkeyHandler CreateHotkeyHandler() => new() { Execution = CreateExecution() };
    /// <summary>Creates sequences whose timers must be canceled or disposed when the owner leaves.</summary>
    public KeySequenceHandler CreateSequenceHandler() => new(_settings.SequenceOverlapPolicy) { Execution = CreateExecution(), Isolation = _settings.SequenceIsolation };

    private KeyboardActionDispatcher CreateExecution()
    {
        var execution = new KeyboardActionDispatcher { EnableMetrics = _settings.EnableMetrics };
        execution.Failed += (_, error) => _logger.LogError(error.Exception, "Keyboard callback failed: {Operation}", error.Operation);
        return execution;
    }
}
