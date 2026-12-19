# Changelog

All notable changes to this project are documented in this file. The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [2.6.0] - 2026-12-18

### Added

- Optional reader-wide duplicate history, invalid delimiter replay and final frame rejection events.
- Per-source sequence progress and session capacity diagnostics.
- Bounded conflict reports with exact totals, validated calibration profiles and revision-checked JSON import previews.
- Scanner simulator, contextual import checks and a separate sample health panel.

### Fixed

- Duplicate timing after speculative input, stale progress after reset and attribution of deferred sequence actions.
- Key phase, repeat and inactive window explanations, descriptor continuity, cancellation precedence and non-breaking space round trips.

### Changed

- Share sequence definitions across isolated sessions, create cursors on demand and reuse the built-in binding index for routing explanations.
- Compare public API changes against 2.5.0. See the [upgrade guide](docs/capture-26.md).

## [2.5.0] - 2026-12-18

### Added

- Scanner transformations and validators, GTIN check digits, configurable duplicate handling and detailed calibration results.
- Per-source sequence sessions, connection policies, route explanations and anonymous rejection and reset counters.
- Versioned shortcut profile JSON and a two-command editor in the sample.

### Fixed

- Replay speculative input when a longer delimiter fails without consuming the following event.
- Keep scanner state across display-name changes, serialize reentrant notifications and cancel queued sequence callbacks by origin.
- Apply the same timing rules in calibration and scanning. Respect scope propagation and equivalent descriptors in conflict analysis.

### Changed

- Share session tracking and routing plans, separate registration ownership and reuse versioned binding indexes and delimiter timers.

## [2.4.0] - 2026-12-18

### Added

- Scanner match policies, optional progress, shortcut profiles, origin-aware conflict analysis and capture health snapshots.
- Concurrent gesture and calibration policies, calibration progress, discarded sample limits and validation against fresh samples.
- MVVM sample with a session-only profile editor and a calibration wizard. See [the migration guide](docs/capture-24.md).

### Fixed

- Avoid duplicate scans for fixed frames followed by delimiters. Wait for a viable longer delimiter before rejecting a short candidate.
- Resolve native text consistently and interrupt calibration when the active source loses its route, focus or connection.
- Preserve the original registration when a duplicate token is disposed. Cancel pending hotkeys selectively and keep rejected dispatches unhandled.

### Changed

- Separate platform leases from dispatch. Reuse device selection, group conflicts by gesture and refresh only affected XAML shortcuts.
- Compare the package against 2.3.0 and check profile switching and calibration cancellation in Windows XAML integration.

## [2.3.0] - 2026-12-18

### Added

- Customizable XAML shortcuts with atomic import, export and reset, temporary gesture capture and scanner calibration from timing samples.
- Batch handler registration, contextual input resets and explicit page routing modes.

### Changed

- Visible XAML pages now route shortcuts to their own window on Windows and Android. Set `RoutingMode="Application"` to share them.
- Scanner and sequence progress resets by default when an exclusive or bubbling route changes for the source. Set `ScopeInterruption` to `Preserve` to retain progress.
- Incremental page binding updates and fewer allocations when publishing indexed handler registrations.

### Fixed

- Scanner reads reject mismatched services and incompatible filters, respect profile device selection and distinguish profile expiration from read deadlines.
- Asynchronous handler cancellation runs outside the caller's thread and asynchronous disposal waits for cancellation callbacks.


## [2.2.0] - 2026-12-17

### Added

- Single and streaming barcode reads, nested capture scopes, active binding inspection and page commands in XAML.
- Optional shortcut generator and retail GS1 parser previews. The standalone core remains a private experiment.
- Sample diagnostics with opt-in input display and aggregate JSON export.

### Changed

- Index eligible device registrations while preserving dispatch order and custom filters.
- Compare benchmarks against a reviewed baseline and public APIs against 2.1.0. Validate physical device configuration and retry delayed NuGet indexing during release.

## [2.1.0] - 2026-12-13

### Added

- Optional `FocusInterruptionPolicy.ResetPartialInput` for scanner and sequence input excluded by focus rules. The default is `Preserve`.
- Offline release recovery checks and filtered dispatch benchmarks covering 1 to 1,000 registrations.

### Fixed

- Preserve original scanner timestamps after delimiter mismatches, overlapping sequence suffixes and Unicode separator gestures.
- Restore event origin between handlers, deduplicate equivalent filters and invalidate pending work when a window closes.
- Recover from asynchronous hotkey scheduling failures and verify signed NuGet content and symbols independently on release retries.

### Changed

- Validate and snapshot runtime options at registration. Split capture, scanner, sequence and hotkey responsibilities while preserving public namespaces.
- Keep the compatible 2.x assembly version stable at `2.0.0.0`.

## [2.0.0] - 2026-12-13

### Capture reliability and workflows

- Track retiring workers before invoking cancellation, skip removed registrations and reuse dispatch snapshots.
- Preserve completed sequence actions when the input source changes and notify observers of cleared progress.
- Add window filters, page and focus control, MVVM command bindings and five async hotkey concurrency policies.
- Resolve scanner terminators from layout text, isolate windows and connections, support start sentinels, compound delimiters, fixed lengths and content-free rejections.
- Monitor Android keyboard connections and metadata changes through the injectable device service.

### Audit stabilization

- Expose capture state and binding inspection through segregated injectable interfaces sharing the pipeline singleton, without adding requirements to `IKeyHandlerService`.
- Compile the README page example with the sample, enforce documentation/source parity, and stress repeated lifecycle and saturated-queue shutdown.

- Preserve independent scanner sessions, shifted text, spaces and Unicode payloads.
- Correct longest-sequence arbitration, repeated prefixes, idle expiry and lifecycle cancellation.
- Bound and serialize async registrations; isolate cancellation failures and support awaited shutdown.
- Add location-aware bindings, conflict queries, injected UI dispatch, callback error reporting and bounded opt-in replay.
- Redact diagnostic content by default; expose attachment/capability snapshots.
- Correct Windows PrintScreen/numpad Enter and use native text translation; validate global-hotkey thread affinity and allocate unique native IDs.
- Add tests against the actual assembly, caller-owned handler factory, publication consumer validation and historical benchmark gates.
- Behavioral changes: `IsCapturing` requires attachment; invalid key assignment preserves previous state; subscriber exceptions are reported instead of escaping input dispatch.

### Added

- .NET MAUI 10 targets for Android, Windows, iOS, and Mac Catalyst.
- Typed `KeyboardKey`, `KeyModifiers`, and `KeyGesture` contracts with validated parsing.
- Disposable, priority-ordered registrations, reference-counted native attachments, capture scopes, and nest-safe capture suspension.
- Structured diagnostics with native key/scan codes, event type, repeat count, location, and input-device metadata.
- Configurable scanner profiles with device filters, custom terminators, prefix/suffix handling, timing validation, bounded buffers, and detailed results.
- Optional key-up and native auto-repeat capture plus detached, cancellable `IAsyncKeyHandler` execution.
- Reusable `KeyboardDeviceFilter` routing at registration and scope level.
- Advanced key sequences with shared-prefix support, explicit overlap policies, cancellation, detached progress snapshots, and progress notifications.
- Layout-aware Apple symbol translation through `IKeyboardLayoutTranslator` and a bounded `KeyboardLayoutTranslationCache`, retaining the USB HID US fallback.
- Multiple-window capture on Windows, lifecycle-safe Activity rebinding on Android, and physical-keyboard capture on Apple platforms.
- True Windows operating-system global hotkeys through `IGlobalHotkeyService`.
- Opt-in `System.Diagnostics.Metrics` counters and latency histogram with a disabled-by-default zero-allocation branch.
- BenchmarkDotNet coverage and a versioned performance policy for normalization, dispatch, hotkey lookup, scanner buffering, and metrics overhead.
- Android UI Automator coverage plus an optional Firebase Test Lab physical-device workflow.
- WinUI runtime integration coverage for key-down/up, two windows, content replacement, attach/detach, and `WM_HOTKEY` unregister behavior.
- Package/API compatibility gates prepared against the first published 2.x baseline.
- A Docfx documentation site with compiled examples and platform/scanner/hotkey/kiosk/sequence/troubleshooting guides.
- A guarded release workflow that produces SPDX SBOM, SHA-256 checksums, GitHub provenance/SBOM attestations, NuGet Trusted Publishing, and post-publish restore smoke tests.
- A diagnostic sample page covering scopes, suspension, scanner profiles, sequences, diagnostics, device metadata, and Windows global hotkeys.

### Changed

- 2.x requires .NET MAUI 10; .NET MAUI 8 compatibility maintenance remains isolated on `codex/net8-maintenance-1.x`.
- Microsoft.Maui.Controls is pinned to 10.0.100 and tests retain the Apache-licensed FluentAssertions 6.x line.
- Platform handler implementations are internal; custom integrations use `IPlatformKeyHandler`.
- The package no longer roots its entire assembly during trimming and now runs trim/AOT analysis without blanket warning suppression.
- Every public API member ships XML documentation, and package releases are validated structurally before publication.
- The expansion policy keeps Tizen, Linux, Windows Raw Input, Android USB Host, and Apple HID-specific work outside the core package until their hardware/maintenance gates are met.

### Fixed

- Android F1-F12 and numpad Enter no longer fail because of native flag combinations; window-scoped keyboard events no longer require `FLAG_FROM_SYSTEM`.
- Held Android keys no longer flood hotkeys or scanner buffers unless repeat capture is enabled.
- Windows capture waits for content, follows content replacement, tracks the exact subscribed element, and closes attach/dispose races symmetrically.
- Android callback chaining survives Activity recreation and wrappers installed by other libraries.
- Hotkey registration, handler dispatch, scanner buffering, sequence progress, and lifecycle teardown are thread-safe and deterministic.
- Invalid multi-character hotkeys fail explicitly instead of silently registering their first character.
- Barcode validation applies to the transformed payload and prevents unbounded input growth.

## [1.0.2] - 2024-11-23

### Changed

- Improved hotkey normalization and reduced allocations in keyboard processing.

## [1.0.1] - 2024-11-21

### Added

- Extended framework support and input handling improvements.

## [1.0.0] - 2024-11-21

### Added

- Initial Windows and Android keyboard capture, hotkey, and barcode-scanner support.

[Unreleased]: https://github.com/afernandes/GlobalKeyboardCapture.Maui/compare/v2.6.0...HEAD
[2.6.0]: https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v2.6.0
[2.5.0]: https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v2.5.0
[2.4.0]: https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v2.4.0
[2.3.0]: https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v2.3.0
[2.2.0]: https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v2.2.0
[2.1.0]: https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v2.1.0
[2.0.0]: https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v2.0.0
[1.0.2]: https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v1.0.2
[1.0.1]: https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v1.0.1
[1.0.0]: https://github.com/afernandes/GlobalKeyboardCapture.Maui/releases/tag/v1.0.0
