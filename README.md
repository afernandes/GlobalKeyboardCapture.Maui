# GlobalKeyboardCapture.Maui

English | [Español](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/main/README.es-ES.md)

> **New in 2.6.0** — [Preview profile changes, inspect conflicts in pages and simulate scanner input](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/capture-26.md).

> **Introduced in 2.5.0** — [Validate GTIN, flag repeated scans, isolate sequences and exchange shortcut profiles as JSON](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.5.0/docs/capture-25.md). Inspect routing decisions and see rejection counts by cause.

> **Introduced in 2.4.0** — [Scanner arbitration, user profiles, calibration and capture health](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.4.0/docs/capture-24.md). Try the shortcut editor and calibration wizard in the sample.

> **Introduced in 2.3.0** — [Remappable shortcuts, gesture capture, scanner calibration and migration guidance](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.3.0/docs/capture-23.md). Page bindings now default to window routing on Windows and Android. Changing exclusive or bubbling routes resets affected partial input by default.

> **Also available** — [Read barcodes asynchronously, nest capture scopes and bind XAML commands](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/capture-preview.md). The sample hides input by default. Only reveal synthetic test data.

Application-wide physical-keyboard capture for .NET MAUI, with typed hotkeys, keyboard-wedge barcode scanning, key sequences, diagnostics, and Windows operating-system global hotkeys.

[![NuGet](https://img.shields.io/nuget/v/GlobalKeyboardCapture.Maui.svg)](https://www.nuget.org/packages/GlobalKeyboardCapture.Maui/)
[![NuGet downloads](https://img.shields.io/nuget/dt/GlobalKeyboardCapture.Maui.svg)](https://www.nuget.org/packages/GlobalKeyboardCapture.Maui/)
[![License](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/LICENSE)
[![.NET](https://img.shields.io/badge/.NET_MAUI-10.0-512BD4)](https://dotnet.microsoft.com/apps/maui)

> **Application-wide is not OS-global.** Normal handlers capture keys while one of the application's windows is active. `IGlobalHotkeyService` is a separate Windows-only feature that can activate while another application has focus.

[NuGet 2.6.0](https://www.nuget.org/packages/GlobalKeyboardCapture.Maui/2.6.0) · [Release notes](https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v2.6.0) · [API reference](https://afernandes.github.io/GlobalKeyboardCapture.Maui/) · [Wiki em português](https://github.com/afernandes/GlobalKeyboardCapture.Maui/wiki)

| Goal | Start here |
|---|---|
| Install the package and enable capture | [Setup](#installation) and [page example](#register-handlers-safely) |
| Bind a view model or avoid duplicate refreshes | [Commands and async hotkeys](#commands-and-async-hotkeys) |
| Wait for one code or process a stream | [Asynchronous reads](#asynchronous-barcode-reads) |
| Isolate a dialog or bind a command in XAML | [Page shortcuts](#page-shortcuts-and-nested-scopes) |
| Read a scanner alongside a keyboard | [Framing](#scanner-profiles) and [device routing](#route-input-by-device) |
| Keep shortcuts out of editors and other windows | [Page focus and windows](#page-focus-and-windows) |
| Upgrade an existing app | [Migration from 1.x](#migrating-from-1x-to-2x) |

## Supported versions and platforms

| Package line | .NET MAUI | Android | Windows | iOS | Mac Catalyst | Policy |
|---|---:|:---:|:---:|:---:|:---:|---|
| 2.x | 10 | ✅ | ✅ | ✅ | ✅ | Active feature development |
| 1.x | 8 | ✅ | ✅ | — | — | Compatibility maintenance on `codex/net8-maintenance-1.x` |

.NET MAUI 8 workloads are outside Microsoft's supported lifecycle. The 1.x branch remains available for compatibility, but cannot receive platform security fixes that Microsoft no longer publishes. New platforms and features are developed on 2.x.

Minimum platform versions for 2.x are Android 5.0 (API 21), Windows 10 build 17763, iOS 15, and Mac Catalyst 15.

## Highlights

- Deterministic, priority-ordered handler pipeline with disposable registrations.
- Typed `KeyboardKey`, `KeyModifiers`, and `KeyGesture` APIs plus compatible string aliases.
- Scanner profiles with device filters, timing limits, prefixes, suffixes, custom terminators, and bounded buffers.
- Capture scopes and nest-safe suspension tokens for pages, dialogs, and focused text controls.
- Structured native diagnostics and input-device metadata.
- Optional key-up and auto-repeat capture.
- Non-blocking asynchronous handlers with cancellation and event snapshots.
- Ordered key sequences such as `Ctrl+K`, then `Ctrl+C`.
- Multiple-window lifecycle handling on supported platforms.
- True Windows global hotkeys through `RegisterHotKey` / `WM_HOTKEY`.
- Trimming and AOT analysis with no reflection-based preservation rules.

## Installation

Version 2.6.0 targets .NET MAUI 10. For migration from 1.x, review the [breaking changes](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/CHANGELOG.md).

```bash
dotnet add package GlobalKeyboardCapture.Maui --version 2.6.0
```

The package requires `Microsoft.Maui.Controls` 10.0.100 or later in the MAUI 10 line. If restore reports NU1605 because the app pins an older version, update its direct reference or central package version. The sample uses 10.0.100.

## Configure MAUI

Both calls are required: one wires native lifecycle events and the other registers services.

```csharp
using GlobalKeyboardCapture.Maui.Configuration;

public static MauiApp CreateMauiApp()
{
    var builder = MauiApp.CreateBuilder();

    builder
        .UseMauiApp<App>()
        .UseKeyboardHandling();

    builder.Services.AddKeyboardHandling(options =>
    {
        options.StopOnHandled = true;
        options.CaptureKeyUp = false;
        options.AllowKeyRepeat = false;
        options.EnableDiagnostics = false;

        options.BarcodeProfiles.Add(new BarcodeScannerProfile("Retail")
        {
            InterCharacterTimeout = TimeSpan.FromMilliseconds(120),
            MaxAverageInterCharacterDelay = TimeSpan.FromMilliseconds(60),
            MinLength = 5,
            MaxLength = 128
        });
    });

    return builder.Build();
}
```

`StopOnHandled` defaults to `false` for 1.x compatibility. When enabled, dispatch stops after the first handler that sets `KeyEventArgs.Handled = true`.

## Register handlers safely

Use a scope or retain the returned registration token. Higher priorities run first; equal priorities preserve registration order. Prefer `KeyboardHandlerFactory` for caller-owned page handlers instead of resolving disposable transients from the root container.

```csharp
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Handlers;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;

public sealed class CheckoutPage : ContentPage
{
    private readonly IKeyHandlerService _keyboard;
    private readonly BarcodeHandler _barcode;
    private readonly HotkeyHandler _hotkeys;
    private IKeyboardCaptureScope? _scope;
    private readonly Label _status = new() { Text = "Ready" };
    private IDisposable? _editRegistration;

    public CheckoutPage(
        IKeyHandlerService keyboard,
        KeyboardHandlerFactory factory)
    {
        _keyboard = keyboard;
        _barcode = factory.CreateBarcodeHandler();
        _hotkeys = factory.CreateHotkeyHandler();
        Content = _status;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_scope is not null)
            return;
        _barcode.ScanCompleted += OnScanCompleted;
        _editRegistration = _hotkeys.RegisterHotkey("F2", () => _status.Text = "Edit mode");
        _scope = _keyboard.CreateScope("Checkout");
        _scope.RegisterHandler(_barcode, priority: 100);
        _scope.RegisterHandler(_hotkeys, priority: 50);
    }

    protected override void OnDisappearing()
    {
        _scope?.Dispose();
        _scope = null;
        _barcode.ScanCompleted -= OnScanCompleted;
        _editRegistration?.Dispose();
        _editRegistration = null;
        _barcode.ResetInput();
        base.OnDisappearing();
    }

    private void OnScanCompleted(object? sender, BarcodeScanResult scan) =>
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_scope is not null)
                _status.Text = $"Scan received ({scan.CharacterCount} UTF-16 units)";
        });
}
```

Calling `RegisterHandler` more than once for the same handler and scope is idempotent. Disposing an old token never removes a newer replacement registration.

The example retains its handlers while the page can reappear. Dispose caller-owned handlers when their owner is permanently retired. Scope disposal removes registrations, not ownership of the handler itself. Use separate instances when state must be independent. Context-aware handlers can discard pending work by input source. A full reset still affects the entire instance.

This page example is mirrored in [CheckoutPage.cs](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/snippets/CheckoutPage.cs), compiled by the sample for each target. A test checks that the README and compiled source remain identical.

## Let users choose a shortcut

Add a default to the existing `AddKeyboardHandling` callback.

```csharp
options.Shortcuts.Add("diagnostics.clear", "Ctrl+L");
```

Bind the identifier on a visible page with `xmlns:keys="clr-namespace:GlobalKeyboardCapture.Maui.Xaml;assembly=GlobalKeyboardCapture.Maui"`.

```xml
<keys:Keyboard.Bindings>
    <keys:KeyboardBinding ShortcutId="diagnostics.clear"
                          Command="{Binding ClearLogCommand}" />
</keys:Keyboard.Bindings>
```

Inject `KeyGestureReader` and `IKeyboardShortcutService`. Start capture from an explicit user action and cancel it when the page disappears.

```csharp
var capture = await reader.CaptureAsync(cancellationToken: cancellationToken);
if (capture.Gesture is { } gesture && shortcuts.TryRebind("diagnostics.clear", gesture))
{
    var settings = shortcuts.Export();
    // Store settings with the current user's preferences.
}
```

Restore preferences with `TryImport`. Invalid or conflicting catalog entries leave the active mappings unchanged. Call `Reset()` to restore defaults. To share a command across windows, explicitly set `RoutingMode="Application"`. The default on Apple uses the application-wide keyboard source.

## Typed gestures and app-wide hotkeys

Typed gestures avoid spelling errors and are the preferred API for reusable code.

```csharp
using GlobalKeyboardCapture.Maui.Core.Models;

IDisposable saveRegistration = hotkeys.RegisterHotkey(
    new KeyGesture('S', KeyModifiers.Control),
    Save);

IDisposable escapeRegistration = hotkeys.RegisterHotkey(
    new KeyGesture(KeyboardKey.Escape),
    Cancel);

saveRegistration.Dispose();
```

The string API remains available and is case/order insensitive. Aliases include `Control` → `Ctrl`, `Command`/`Windows` → `Win`, `Escape` → `Esc`, `Return` → `Enter`, `PgUp`, `PgDn`, `PrtSc`, and `Pause`.

`KeyGesture.ToString()` and `KeyEventArgs.ToString()` use the canonical modifier order `Ctrl+Alt+Shift+Win`. That representation is a compatibility contract.

Use `KeyBinding` to distinguish physical locations, for example `new KeyBinding(KeyGesture.Parse("Ctrl+Enter"), KeyLocation.Numpad)`. Location-specific hotkeys take precedence over a generic registration of the same gesture. `TryRegisterHotkey` rejects overlaps without replacing an existing binding. See [hotkeys and conflict detection](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/hotkeys.md).

## Commands and async hotkeys

Use the same `HotkeyHandler` instance registered with your scope. In this example `SearchCommand` implements `ICommand` and `RefreshAsync` accepts a `CancellationToken` and returns a `Task`. Keep the registration tokens while the page is active and dispose them on exit.

```csharp
using GlobalKeyboardCapture.Maui.Core.Execution;

var searchToken = hotkeys.RegisterCommand("F2", viewModel.SearchCommand);
var refreshToken = hotkeys.RegisterHotkeyAsync(
    "F5", viewModel.RefreshAsync, KeyboardConcurrencyPolicy.KeepLatest);
```

A disabled command lets the key pass through unless you specify `consumeWhenDisabled: true`. Keep `CanExecute` fast because the first check runs on the input thread. Subscribe to `hotkeys.Execution.Failed` to observe errors.

| Policy | While a call is running |
|---|---|
| `IgnoreWhileRunning` (default) | Ignore repeated requests. |
| `KeepLatest` | Retain one pending request. |
| `Queue` | Run requests in order. The default limit is 32 pending calls. Overflow raises a failure notification. |
| `CancelPrevious` | Request cancellation and start immediately. Calls may overlap. |
| `Parallel` | Allow concurrent calls. |

## Windows OS-global hotkeys

Resolve `IGlobalHotkeyService` and check capability before registration. Other platforms provide a discoverable unsupported implementation instead of failing dependency injection.

```csharp
private IDisposable? _globalRegistration;

void RegisterGlobalShortcut(IGlobalHotkeyService globalHotkeys)
{
    if (!globalHotkeys.IsSupported || !globalHotkeys.IsAttached)
        return;

    _globalRegistration = globalHotkeys.RegisterHotkey(
        "Ctrl+Alt+G",
        BringApplicationToFront,
        suppressRepeat: true);
}
```

Windows can reject a combination already owned by another process. Registration then throws `InvalidOperationException` with the native error as its inner exception. Dispose the token or call `ClearHotkeys()` during teardown.

Synchronous registration, unregistration and clearing require the owning window's dispatcher thread. From another thread, use `RegisterHotkeyAsync` with an `IKeyboardDispatcher` for that window. Off-thread token disposal queues native unregistration; it does not wait for the window to process it.

## Asynchronous barcode reads

Configure a [scanner profile](#scanner-profiles) in `AddKeyboardHandling`. Inject `GlobalKeyboardCapture.Maui.Handlers.BarcodeReader` and start reading once a window is attached. Each reader accepts one active operation. Cancel the page token when the page disappears.

```csharp
using GlobalKeyboardCapture.Maui.Handlers;

static Task<BarcodeReadResult> ReadOneAsync(BarcodeReader reader, CancellationToken token)
    => reader.ReadAsync(TimeSpan.FromSeconds(5), token);

static async Task MonitorAsync(BarcodeReader reader, Action<BarcodeReadResult> observe,
    CancellationToken token)
{
    await foreach (var result in reader.ReadAllAsync(token, capacity: 64))
        observe(result);
}
```

Only `Success` carries a decoded value. A rejected frame ends a single read, while a stream can receive later frames. Check `Status` for timeout, cancellation, scope closure, a selected device disconnect or unavailable capture. The input thread never waits for a slow consumer. A full queue drains pending frames, reports `Overflow` and ends the stream. Reconcile the last confirmed item before restarting. Avoid processing the same item through a second scanner handler.

## Page shortcuts and nested scopes

Add `xmlns:keys="clr-namespace:GlobalKeyboardCapture.Maui.Xaml;assembly=GlobalKeyboardCapture.Maui"` to the page. Place this collection inside the page before its content. The page binding context supplies an `ICommand` named `SaveCommand`.

```xml
<keys:Keyboard.Bindings>
    <keys:KeyboardBinding Gesture="Ctrl+S" Command="{Binding SaveCommand}" Priority="20" />
</keys:Keyboard.Bindings>
```

Bindings follow page visibility, loading and context changes. For programmatic routing, import `GlobalKeyboardCapture.Maui.Core.Execution` and create a child of the active capture scope.

```csharp
using var dialog = pageScope.CreateChildScope("Scan", CaptureScopeMode.Exclusive);
using var registration = dialog.RegisterHandler(scanner);
```

An exclusive child reserves matching input for its subtree, even while empty. Limit the parent to the scanner device if other keyboards must remain available. Use `Shared` for normal priority order, `Bubble` to try the child before its ancestors, or `Disabled` to activate later. Disposing the parent closes its children. See the [2.2 guide](https://github.com/afernandes/GlobalKeyboardCapture.Maui/wiki/Captura-2-2) for a complete dialog example.

## Scanner profiles

When profiles overlap, set `KeyHandlerOptions.ScannerMatchPolicy` before creating a handler or reader. The default `FirstValid` reserves a compatible trailing delimiter after a fixed frame. For example, a three-character profile and a second profile ending in `!` read `ABC!DEF!` as two codes. Prefer device filters when scanners use different protocols.

| Policy | Behavior |
| --- | --- |
| `FirstValid` | Use the first valid profile at a boundary in configuration order. |
| `HighestPriority` | Prefer the largest profile `Priority` at that boundary. Ties follow configuration order. |
| `LongestMatch` | Wait for a longer delimiter such as `!!` before falling back to `!` at the inter-character deadline. |
| `Independent` | Deliver every successful profile, including overlapping results. |

Subscribe to `ProgressChanged` before reading for content-free progress. Use the completed scan to retrieve the actual value.

Profiles are snapshotted when `BarcodeHandler` is created. Configure them during service registration.

```csharp
var profile = new BarcodeScannerProfile("Warehouse")
{
    Prefix = "]C1",
    Suffix = "!",
    RequirePrefix = true,
    RequireSuffix = true,
    StripPrefix = true,
    StripSuffix = true,
    InterCharacterTimeout = TimeSpan.FromMilliseconds(150),
    MaxAverageInterCharacterDelay = TimeSpan.FromMilliseconds(70),
    MinLength = 8,
    MaxLength = 512,
    DeviceId = 12
};

profile.TerminatorKeys.Clear();
profile.TerminatorKeys.Add(KeyboardKey.Tab);
profile.TerminatorCharacters.Add('\r');
options.BarcodeProfiles.Add(profile);
```

`ScanCompleted` exposes decoded and raw values, profile, duration, character count, terminator, and device metadata. `BarcodeScanned` remains as a value-only compatibility event. Both events run synchronously; marshal UI work yourself. Subscriber failures are isolated and reported through `Execution.Failed`.

Prefixes and suffixes above are literal text, not names for control characters. Lengths use UTF-16 units (`string.Length`). Overflow discards the rest of the frame until a terminator, timeout or reset; it must not turn a truncated suffix into a valid scan. Buffers are independent per profile, platform, window, device ID and connection, with at most 64 device sessions per handler. Unknown device IDs share a session per platform and window. See [scanner framing and limitations](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/scanner.md).

### Framed and fixed-length scans

For a reader that emits STX followed by a payload and CRLF, add this profile inside the existing `AddKeyboardHandling` callback.

```csharp
options.BarcodeProfiles.Add(new BarcodeScannerProfile("Warehouse")
{
    StartCharacter = '\u0002',
    EndDelimiter = "\r\n",
    MinLength = 3,
    MaxLength = 128
});
```

`EndDelimiter` replaces key and character terminators. For ETX use `"\u0003"`. The device must emit the control characters as text. For fixed-length labels, set `FixedLength` instead of `EndDelimiter` and clear `TerminatorKeys` if Enter should not end the frame. Length checks do not validate checksums.

`ScanRejected` reports a reason, profile and window without the payload. Timeouts are detected when input resumes or sessions are reclaimed. One profile may reject input that another accepts.

## Page focus and windows

**Since 2.1.0.** Set `options.FocusInterruption = FocusInterruptionPolicy.ResetPartialInput` to clear unfinished scans and sequences when focus rules exclude an event from the same input source. The default, `Preserve`, keeps the 2.0.0 behavior.

Create a `KeyboardPageScope` on the UI thread before the first appearance of a page or while it is active. Store it until the page is permanently closed.

```csharp
var scope = new KeyboardPageScope(keyboard, page, "Checkout");
scope.IgnoreWhileFocused(searchEntry);
scope.RegisterHandler(hotkeys);
```

The scope follows page visibility. Call `scope.Dispose()` when finished. To filter an attached Windows or Android window, pass `isolateWindow: true` and recreate the scope if its native window changes. Apple keyboard events are application-wide.

On Windows and Android, `options.FocusPolicy` supports `Always` (default), `IgnoreTextInput` and `IgnorePasswordInput`. Unknown focus passes through. For sensitive fields, explicitly suspend capture and disable content diagnostics. Windows OS-global hotkeys are independent.

## Suspend capture around text input

Suspension tokens are nest-safe: capture resumes only after every active token is disposed.

```csharp
private IDisposable? _textInputSuspension;

void OnEntryFocused(object? sender, FocusEventArgs args) =>
    _textInputSuspension ??= keyboard.SuspendCapture();

void OnEntryUnfocused(object? sender, FocusEventArgs args)
{
    _textInputSuspension?.Dispose();
    _textInputSuspension = null;
}
```

`ResumeCapture()` is an escape hatch that clears every active suspension. Prefer token disposal for normal ownership.

Suspension, scope deactivation and handler removal reset built-in partial scans/sequences and invalidate pending actions. Already-started actions are not forcibly aborted; custom stateful handlers can implement `IResettableKeyHandler`.

## Calibrate a keyboard-wedge scanner

Inject `ScannerCalibrationService` and collect test scans with the same device and terminator. The default session requests ten samples within one minute. Escape cancels the session.

```csharp
var result = await calibration.CalibrateAsync(cancellationToken: cancellationToken);
if (result.Status == GestureCaptureStatus.Success)
{
    var profile = result.CreateSuggestedProfile("Checkout");
    // Validate this profile against fresh samples before constructing a new reader.
}
```

Calibration measures character intervals and reports aggregate timing. It requires individual key events. Supply `ExpectedPrefix` only for a known prefix. Test other code lengths and manual typing before adopting the suggestion. Changing an exclusive or bubbling route discards affected partial scans and sequences by default. See the [2.3.0 guide](https://github.com/afernandes/GlobalKeyboardCapture.Maui/wiki/Captura-2-3) for migration options.

## Scanner validation and repeat handling

Inside `AddKeyboardHandling`, register a profile for the expected format. This example removes a literal scanner prefix and checks the GTIN length and check digit. It reports consecutive matches within 300 ms so the application can decide whether to count a second unit.

```csharp
var profile = new BarcodeScannerProfile("Checkout")
{
    MinLength = 8,
    MaxLength = 32,
    Validation = BarcodeValidation.Gtin
};
profile.Transformations.Add(new RemovePrefixTransformation("]E0"));
options.BarcodeProfiles.Add(profile);
options.DuplicateScanPolicy = DuplicateScanPolicy.Report;
options.DuplicateScanWindow = TimeSpan.FromMilliseconds(300);
```

Use `ScanCompleted` to read `Value` and `IsDuplicate`. The default policy allows repeated scans. With detection enabled, each source keeps the last decoded value per profile until replacement or session removal. Avoid logging both `RawValue` and `Value`.

The repeat window starts at the accepted delimiter, even when the scanner waits for a longer match. Set `DuplicateHistoryLifetime.Reader` to compare consecutive reads on one reader and call `ClearDuplicateHistory()` when switching users. Use `FrameRejected` for final rejections. `ScanRejected` also includes discarded candidates. Try the sample simulator with a synthetic GTIN before testing a physical scanner.

For interleaved keyboard sequences, set `options.SequenceIsolation = SequenceIsolationMode.PerSource` and create the handler through the factory. Resolve `IKeyboardRouting` and call `Explain(binding, origin)` to inspect static eligibility. The command may still decline input. Resolve `IKeyboardHealthDetails` for anonymous rejection and reset counts.

## Switching users and validating a scanner

Register default commands once. Inject `IKeyboardShortcutProfiles` and call `Validate` to preview an edit or `TryActivate` to replace the current mappings atomically. Each profile starts from application defaults. `IKeyboardShortcutService.TryImport` still applies a partial update. Store the result of `ExportProfile` in your application and load the right profile when the user changes.

Use `IKeyboardBindingCatalog.FindBindings` to check a gesture against shortcuts and sequence prefixes. Use `AnalyzeConflicts(origin)` to restrict conflicts to the current route and device.

For a paged view, inject `IKeyboardConflictQueries` and call `FindConflicts(new KeyboardConflictQuery { MaxResults = 20 }, origin)`. The page includes exact counts and `IsTruncated`. Enable `IncludeSharedPrefixes` to include sibling sequences. Counting can still require comparing every pair in a group.

Use `KeyboardShortcutJson.Serialize(profiles.ExportProfile("checkout", "Checkout"))` to save a profile. Restore it with `profiles.TryActivateJson(json)` and check `Success` and `Issues`. Storage and user identity remain with the application. The extension method lives in `GlobalKeyboardCapture.Maui.Core.Models`.

For interactive import, call `IKeyboardProfileImport.PreviewImport(json)`, inspect `Validation` and show `Changes` before confirmation. Check external page bindings separately. Call `TryApply(preview)` on the same instance and refresh the preview if the shortcut revision has changed.

During calibration, observe `ScannerCalibrationOptions.Progress`, set an explicit `MaxDiscardedSamples` if needed and call `Validate` with a second series of fresh samples. Check `FailureReason`, `ObservedMaximum` and `ObservedAverage` before adopting the suggestion. Gesture capture and calibration allow disjoint filters by default. Choose `RejectIfBusy` for a single request or `CancelPrevious` to replace overlapping requests. See [compiled examples](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/snippets/ScenarioExamples.cs).

## Diagnostics and device metadata

Inject `IKeyboardHealth` and call `GetSnapshot()` for active registrations, pending events, dropped events, scanner counts and UTC activity times. The snapshot omits key and barcode contents.

The [sample](https://github.com/afernandes/GlobalKeyboardCapture.Maui/tree/v2.6.0/GlobalKeyboardCapture.Maui.Sample) lists active bindings and conflicts, tests shortcuts and exports aggregate counters and UI timing. Use synthetic data when revealing input. Ctrl+I inspects active shortcuts and Ctrl+L clears the diagnostic log by default. You can remap it, restore the defaults and calibrate a scanner with three test scans and validate it with three fresh scans. The editor keeps Checkout and Inventory preferences in memory for the session.

Enable diagnostics only while investigating input. Configuration is snapshotted when services/adapters are constructed; configure it before building the app. Diagnostics omit key content, native codes, flags and device identity by default.

```csharp
options.EnableDiagnostics = true;

keyboard.DiagnosticEvent += (_, diagnostic) =>
{
    logger.LogInformation(
        "{Stage} {Platform} reason={Reason}",
        diagnostic.Stage,
        diagnostic.Platform,
        diagnostic.Reason);
};
```

Normalized events expose platform, event type, physical location, native key/scan codes, repeat count, and `KeyboardDeviceInfo`. Native device metadata is best effort; Apple exposes the coalesced physical keyboard rather than a per-device identifier.

Set `IncludeSensitiveDiagnosticData = true` only with explicit consent in a controlled session. This is diagnostic redaction, not redaction of events delivered to handlers. Never collect passwords or payment data. Inject `IKeyboardCaptureStateProvider` for `CaptureState` and `IKeyboardBindingInspector` for `GetBindingConflicts()` (namespace `Core.Execution`). Both share the pipeline singleton; concrete APIs remain available. Declared capabilities do not prove hardware delivery. See [public contracts](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/public-contracts.md). [Recording and replay](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/audit-stabilization.md#diagnóstico-teste-e-replay) are bounded, in-memory and redacted by default; replay targets a handler, never the OS.

## Route input by device

Inject `IKeyboardDeviceService` from `GlobalKeyboardCapture.Maui.Core.Execution`. Android provides a `Devices` snapshot and `DeviceConnected`, `DeviceChanged` and `DeviceDisconnected` events. Unsubscribe when the page closes. Check `IsSupported` first. Other platforms expose an empty inventory. `ConnectionId` distinguishes reconnections that reuse a numeric ID. A device descriptor is a routing hint, not proof of identity.

Use an immutable filter on a registration or scope. Registration and scope filters are combined with AND semantics.

```csharp
var scannerFilter = new KeyboardDeviceFilter(
    deviceId: 12,
    isExternal: true,
    platform: KeyboardPlatform.Android);

using IDisposable registration = keyboard.RegisterHandler(
    barcodeHandler,
    scannerFilter,
    priority: 100);

using IKeyboardCaptureScope scope = keyboard.CreateScope(
    scannerFilter,
    "Dedicated checkout scanner");
```

Device metadata is best effort. A filter with device-specific criteria rejects events whose platform cannot identify the source; a platform-only filter does not require `KeyboardDeviceInfo`.

## Opt-in metrics

Set `options.EnableMetrics = true` only when a `MeterListener` or OpenTelemetry pipeline consumes the meter `GlobalKeyboardCapture.Maui`. Stable counters cover received, dispatched, ignored, repeated, handler invocation/error counts, and handler duration. Metrics are disabled by default; the disabled dispatch path does not initialize instruments or read a clock.

`keyboard.actions.duration` and `keyboard.actions.errors` measure executed callbacks separately from handler dispatch. Factory-created handlers inherit the metrics setting. See [metrics and benchmark gates](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/metrics.md).

## Key-up and repeat events

```csharp
options.CaptureKeyUp = true;
options.AllowKeyRepeat = true;
```

Built-in hotkey, scanner, and sequence handlers react only to key-down. Custom handlers can inspect `KeyEventArgs.EventType` and `IsRepeat`. Defaults remain key-down only with native auto-repeat suppressed.

## Key sequences

```csharp
options.SequenceOverlapPolicy = SequenceOverlapPolicy.PreferLongest;

IDisposable sequenceRegistration = sequenceHandler.RegisterSequence(
    ["Ctrl+K", "Ctrl+C"],
    CommentSelection,
    timeout: TimeSpan.FromSeconds(1.5));

sequenceHandler.ProgressChanged += (_, _) =>
{
    IReadOnlyList<KeySequenceProgress> progress =
        sequenceHandler.GetProgressSnapshot();
};

sequenceHandler.CancelPendingSequences();
```

Sequences require at least two gestures, reject repeat events, reset after the timeout, and execute actions on the MAUI main thread. `ExecuteImmediately` preserves the historical behavior, `PreferLongest` defers a completed prefix until the longer sequence wins or times out, and `RejectAmbiguous` fails registration. Progress snapshots are detached and cancellation keeps registrations intact.

The longest completed prefix survives while waiting for a further extension. Repeated prefixes/suffixes are recognized and partial progress expires even without another key. By default a change of source cancels progress. Select `PerSource`, `PerDevice` or `PerWindow` to isolate up to 64 active sessions. Use `GetProgress()` to inspect active origins and `RejectedSessionRequests` to detect saturation. Deferred actions keep the origin that completed the prefix. The dispatcher can be injected through `Execution` for deterministic tests.

## Asynchronous handlers

Use `IAsyncKeyHandler` for I/O that must not block the native input callback.

```csharp
public sealed class ProductLookupHandler : IAsyncKeyHandler
{
    private readonly Func<CancellationToken, Task> _lookup;

    public ProductLookupHandler(Func<CancellationToken, Task> lookup) =>
        _lookup = lookup ?? throw new ArgumentNullException(nameof(lookup));

    public bool ShouldHandle(KeyEventArgs key) =>
        key.EventType == KeyboardEventType.KeyDown && key.Key == KeyboardKey.F4;

    public async ValueTask HandleKeyAsync(
        KeyEventArgs key,
        CancellationToken cancellationToken)
    {
        await _lookup(cancellationToken);
    }
}
```

Async handlers receive a detached snapshot without the native event reference. Each registration has a serial queue (`AsyncQueueCapacity = 256` by default); different registrations can run concurrently. A full queue rejects the newest event without blocking native input, so delivery is not lossless under saturation. They cannot change native propagation through `Handled`.

Suspension, scope deactivation, removal and service disposal cancel active work cooperatively and discard pending work. Concrete `KeyHandlerService.DisposeAsync()` waits for workers; code that ignores cancellation can prevent completion. Never await disposal from the handler being stopped. See [execution contracts](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/audit-stabilization.md#execução-assíncrona).

## Custom synchronous handlers

```csharp
public sealed class CustomKeyHandler : IKeyHandler
{
    public bool ShouldHandle(KeyEventArgs key) =>
        key.EventType == KeyboardEventType.KeyDown;

    public void HandleKey(KeyEventArgs key)
    {
        Console.WriteLine($"{key.EventType} ({key.Platform})");
        key.Handled = true;
    }
}
```

Synchronous handlers run on the native input thread. Keep them short and marshal UI work with `MainThread.BeginInvokeOnMainThread`.

## Key support matrix

| Key group | Windows | Android | iOS / Mac Catalyst |
|---|---|---|---|
| Letters, digits, common punctuation | ✅ | ✅ | ✅ USB-HID mapping |
| Modifiers | Ctrl, Alt, Shift, Win | Ctrl, Alt, Shift, Meta | Ctrl, Option, Shift, Command |
| Function keys | F1–F24 | F1–F12 | F1–F20 |
| Navigation/editing | ✅ | ✅ | ✅ |
| Numpad Enter location | ✅ `Numpad` via extended-key metadata | ✅ `Numpad` | ✅ `Numpad` |
| Lock / Print Screen / Pause | ✅ | Device-dependent | HID keys when delivered |
| Volume, media, Back, Forward, Search | OS-global registration; app capture varies | ✅ | Not currently normalized |
| Key-up | Opt-in | Opt-in | Opt-in |
| Multiple windows | ✅ | Active Activity rebind | App-level coalesced keyboard |
| Prevent native propagation when handled | ✅ | ✅ | No; Apple GameController keyboard events are observational |
| True OS-global activation | ✅ | — | — |

Keyboard layouts can change printable symbols. Windows and Android use platform labels where available. Apple accepts an optional `IKeyboardLayoutTranslator`; the sample feeds `KeyboardLayoutTranslationCache` from UIKit's layout-aware `UIKey.Characters` and retains the US-style USB HID map as fallback. Use `NativeKeyCode` and diagnostics when physical position matters.

`KeyEventArgs.Text` is layout-produced text, separate from the canonical gesture. Android supplies native Unicode; Windows translates with the current layout without changing dead-key state. `null` means unavailable and an empty string means no text was produced. This does not guarantee IME composition. Apple first-key, layout-switch and initial Caps Lock behavior still require device validation.

## Lifecycle, trimming, and AOT

`UseKeyboardHandling()` attaches native sources when platform views are created and releases them when views are destroyed. Windows supports concurrent windows. Android preserves and forwards the original `Window.Callback` and safely rebinds after Activity recreation.

The package is marked `IsTrimmable` and `IsAotCompatible`, does not root its entire assembly, and contains no reflection-based key mapping. CI builds every platform, runs the platform-neutral suite on Windows and Linux, exercises Android UI Automator and a real WinUI window, and packages symbols. A gated nightly workflow reuses the Android instrumentation APK in Firebase Test Lab physical devices once repository OIDC variables are configured.

## Migrating from 1.x to 2.x

- Move the application to .NET MAUI 10 and install the corresponding workloads.
- Keep both `.UseKeyboardHandling()` and `.AddKeyboardHandling(...)` in shared startup code.
- Prefer `KeyGesture` and registration tokens; legacy string APIs remain compatible.
- Platform handler implementations are internal in 2.x. Implement or inject `IPlatformKeyHandler` for custom adapters.
- `IKeyHandlerService` now includes attachment leases, priorities, scopes, suspension, diagnostics, and state introspection.
- iOS and Mac Catalyst are first-class targets; unsupported OS-global hotkeys are discoverable through `IsSupported`.

See [CHANGELOG.md](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/CHANGELOG.md) for the full release history and [ROADMAP.md](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/ROADMAP.md) for validation status and future work.

## Build and test

```bash
dotnet restore GlobalKeyboardCapture.Maui.sln
dotnet test --project GlobalKeyboardCapture.Maui.Tests/GlobalKeyboardCapture.Maui.Tests.csproj -c Release
dotnet build GlobalKeyboardCapture.Maui/GlobalKeyboardCapture.Maui.csproj -c Release -f net10.0-android
dotnet build GlobalKeyboardCapture.Maui/GlobalKeyboardCapture.Maui.csproj -c Release -f net10.0-windows10.0.19041.0
dotnet build GlobalKeyboardCapture.Maui/GlobalKeyboardCapture.Maui.csproj -c Release -f net10.0-ios
dotnet build GlobalKeyboardCapture.Maui/GlobalKeyboardCapture.Maui.csproj -c Release -f net10.0-maccatalyst
dotnet pack GlobalKeyboardCapture.Maui/GlobalKeyboardCapture.Maui.csproj -c Release
```

## Contributing

Issues and pull requests are welcome. Include the platform, native diagnostic fields, keyboard/scanner model, layout, and a minimal reproduction when reporting a missing key.

Collect sensitive diagnostic fields only in a controlled reproduction and remove personal content and device identifiers before posting. Build the sample for every affected target, not just the library. Run MAUI builds serially with `--disable-build-servers`; do not pass that option to the Microsoft.Testing.Platform test runner.

On Windows, also run `dotnet test --project GlobalKeyboardCapture.Maui.ConsumerTests/GlobalKeyboardCapture.Maui.ConsumerTests.csproj -c Release` to test the real library assembly. Build/test success is not physical keyboard validation. See [release gates](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/release.md), [Android device validation](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/docs/android-device-validation.md) and the [roadmap](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/ROADMAP.md) before publication.

## License

Licensed under the [MIT License](https://github.com/afernandes/GlobalKeyboardCapture.Maui/blob/v2.6.0/LICENSE). Copyright Anderson Fernandes do Nascimento.
