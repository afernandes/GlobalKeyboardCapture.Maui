using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;
using Microsoft.Extensions.Logging;

namespace GlobalKeyboardCapture.Maui.Core.Services;

internal sealed class CaptureDiagnostics(CaptureSettings options, ILogger logger, object sender)
{
    internal event EventHandler<KeyboardDiagnosticEventArgs>? DiagnosticEvent;

    internal void Report(KeyboardDiagnosticEventArgs diagnostic)
    {
        if (!options.EnableDiagnostics)
            return;

        if (!options.IncludeSensitiveDiagnosticData)
            diagnostic = new KeyboardDiagnosticEventArgs(diagnostic.Stage, diagnostic.Platform, null,
                nativeAction: diagnostic.NativeAction, repeatCount: diagnostic.RepeatCount,
                reason: diagnostic.Reason, timestamp: diagnostic.Timestamp);

        logger.LogInformation(
            "Keyboard event {Stage}: Platform={Platform}, Key={NormalizedKey}, NativeKeyCode={NativeKeyCode}, ScanCode={ScanCode}, Action={Action}, Flags={Flags}, Repeat={RepeatCount}, DeviceId={DeviceId}, Reason={Reason}",
            diagnostic.Stage,
            diagnostic.Platform,
            diagnostic.NormalizedKey,
            diagnostic.NativeKeyCode,
            diagnostic.NativeScanCode,
            diagnostic.NativeAction,
            diagnostic.NativeFlags,
            diagnostic.RepeatCount,
            diagnostic.Device?.Id,
            diagnostic.Reason);

        try
        {
            if (DiagnosticEvent is { } handlers)
                foreach (EventHandler<KeyboardDiagnosticEventArgs> handler in handlers.GetInvocationList())
                {
                    try { handler(sender, diagnostic); }
                    catch (Exception exception) { logger.LogError(exception, "A diagnostic subscriber failed"); }
                }
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "A keyboard diagnostic subscriber failed");
        }
    }

}
