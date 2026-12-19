# GlobalKeyboardCapture.Maui

Capture physical keyboard input across an active .NET MAUI application on Windows, Android, iOS and Mac Catalyst. Bind shortcuts to commands, recognize key sequences and read keyboard-wedge scanners without keeping a text field focused. Only the Windows global hotkey service works outside the active application.

## Install

For version 2.6.0, use .NET MAUI 10 and Microsoft.Maui.Controls 10.0.100 or later in the MAUI 10 line.

```sh
dotnet add package GlobalKeyboardCapture.Maui --version 2.6.0
```

## Configure the app

In MauiProgram.cs, add the configuration namespace and register both the native lifecycle hooks and the application services before building the app.

```csharp
using GlobalKeyboardCapture.Maui.Configuration;
```

```csharp
builder.UseKeyboardHandling();
builder.Services.AddKeyboardHandling(options => options.StopOnHandled = true);
```

Register handlers when a page appears and dispose their registration tokens when it disappears. Keep the original token if a handler is registered twice. Avoid logging typed text and scanned codes.

## New in 2.6.0

- Choose how to handle invalid delimiter extensions and keep optional duplicate history across reads.
- Observe final frame rejections, per-source sequence progress and session capacity.
- Request bounded conflict reports with exact totals through `IKeyboardConflictQueries`.
- Preview JSON changes through `IKeyboardProfileImport` before applying a profile. Check external bindings in the target page as well.

## Other features

- Transform barcode values, validate GTIN check digits and choose how to handle repeated scans. Repeats are allowed by default.
- Compare fresh calibration samples with `ScannerCalibrationResult.Validate` and inspect the reason for a failed validation.
- Isolate sequences by source, window or device with `SequenceIsolationMode`.
- Exchange shortcut profiles with `KeyboardShortcutJson` and activate validated changes atomically.
- Inspect routing decisions with `IKeyboardRouting.Explain` and anonymous counters with `IKeyboardHealthDetails.GetDetailedSnapshot`.

[Setup and examples](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/README.md#configure-maui) · [2.6.0 guide in Portuguese](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/capture-26.md) · [Sample app](https://github.com/afernandes/GlobalKeyboardCapture.Maui/tree/v2.6.0/GlobalKeyboardCapture.Maui.Sample) · [Wiki](https://github.com/afernandes/GlobalKeyboardCapture.Maui/wiki)
