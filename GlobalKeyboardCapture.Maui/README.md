# GlobalKeyboardCapture.Maui

Capture physical keyboard input across an active .NET MAUI application on Windows, Android, iOS and Mac Catalyst. Bind shortcuts to commands, recognize key sequences and read keyboard-wedge scanners without keeping a text field focused. Only the Windows global hotkey service works outside the active application.

## Install

For version 2.4.0, use .NET MAUI 10 and Microsoft.Maui.Controls 10.0.100 or later in the MAUI 10 line.

```sh
dotnet add package GlobalKeyboardCapture.Maui --version 2.4.0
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

## Features in 2.4.0

- Use `ScannerMatchPolicy` to resolve competing profiles and `ProgressChanged` to track a scan without exposing its contents.
- Activate a user's shortcuts with `IKeyboardShortcutProfiles.TryActivate`. Commands omitted from the profile return to their defaults.
- Collect a second series of samples and call `AcceptsValidation` before adopting a suggested scanner profile.
- Inspect conflicts with `IKeyboardBindingCatalog` and read aggregate activity from `IKeyboardHealth.GetSnapshot()`.

[Setup and examples](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.4.0/README.md#configure-maui) · [2.4.0 guide in Portuguese](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.4.0/docs/capture-24.md) · [Sample app](https://github.com/afernandes/GlobalKeyboardCapture.Maui/tree/v2.4.0/GlobalKeyboardCapture.Maui.Sample) · [Wiki](https://github.com/afernandes/GlobalKeyboardCapture.Maui/wiki)
