#if WINDOWS
using System.Runtime.InteropServices;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using Microsoft.Maui.Platform;
using WinUIButton = Microsoft.UI.Xaml.Controls.Button;
using WinUIControl = Microsoft.UI.Xaml.Controls.Control;
using WinUIFocusState = Microsoft.UI.Xaml.FocusState;

namespace GlobalKeyboardCapture.Maui.Sample;

internal static class WindowsRuntimeIntegration
{
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const int SW_RESTORE = 9;
    private const byte VK_CONTROL = 0x11;
    private const byte VK_MENU = 0x12;
    private const byte VK_F7 = 0x76;
    private const byte VK_F8 = 0x77;
    private const byte VK_F9 = 0x78;
    private const byte VK_F10 = 0x79;
    private const byte VK_F11 = 0x7A;
    private const byte VK_F6 = 0x75;

    private static int _started;
    private static int _nativePreviewKeyDownCount;
    private static int _nativePreviewKeyUpCount;
    private static nint _focusedWindowHandle;

    public static void TryStart(
        Page page,
        IKeyHandlerService service,
        IGlobalHotkeyService globalHotkeys)
    {
        if (!string.Equals(
                Environment.GetEnvironmentVariable("GKC_WINDOWS_INTEGRATION"),
                "1",
                StringComparison.Ordinal)
            || Interlocked.Exchange(ref _started, 1) != 0)
        {
            return;
        }

        var outputPath = Environment.GetEnvironmentVariable("GKC_WINDOWS_INTEGRATION_OUTPUT")
            ?? Path.Combine(Path.GetTempPath(), "gkc-windows-integration.log");
        File.WriteAllText(outputPath, $"INFO HarnessScheduled{Environment.NewLine}");
        _ = RunAsync(page, service, globalHotkeys, outputPath);
    }

    private static async Task RunAsync(
        Page page,
        IKeyHandlerService service,
        IGlobalHotkeyService globalHotkeys,
        string outputPath)
    {
        var evidence = new List<string> { "INFO HarnessScheduled" };
        var exitCode = 0;
        RuntimeRecordingHandler? recorder = null;

        try
        {
            Microsoft.Maui.Controls.Window? firstWindow = null;
            await WaitUntilAsync(
                () => (firstWindow = page.Window) is not null,
                "MAUI window assignment");

            recorder = new RuntimeRecordingHandler();
            using var recorderRegistration = service.RegisterHandler(recorder, priority: int.MaxValue);
            await WaitUntilAsync(() => service.PlatformViewCount == 1, "initial window attachment");

            await WaitUntilAsync(() => page.IsLoaded, "loaded XAML page");
            VerifyBindings(page, service);
            evidence.Add("PASS XamlBindings");
            if (Environment.GetEnvironmentVariable("GKC_XAML_ONLY") == "1")
            {
#if WINDOWS_INTEGRATION
                await VerifySetupAsync(page, (Core.Services.KeyHandlerService)service);
                evidence.Add("PASS SetupEditorAndCalibration");
                await VerifyWindowBindingsAsync(page, service);
                evidence.Add("PASS WindowBindingIsolation");
#endif
                evidence.Add("RESULT PASS");
                await File.WriteAllLinesAsync(outputPath, evidence);
                Environment.Exit(0);
                return;
            }

            var firstNativeWindow = await WaitForNativeWindowAsync(firstWindow!);
            await ReplaceContentAndFocusAsync(firstNativeWindow, "First integration window");
            await WaitForCaptureReadyAsync(recorder);
            await SendAndExpectAsync(recorder, KeyboardKey.F8, VK_F8);
            evidence.Add("PASS KeyDownKeyUp");

            var application = Application.Current
                ?? throw new InvalidOperationException("MAUI application is unavailable.");
            var secondWindow = new Microsoft.Maui.Controls.Window(new ContentPage
            {
                Content = new Label { Text = "Second integration window" }
            });
            application.OpenWindow(secondWindow);
            await WaitUntilAsync(() => service.PlatformViewCount == 2, "second window attachment");

            var secondNativeWindow = await WaitForNativeWindowAsync(secondWindow);
            await ReplaceContentAndFocusAsync(secondNativeWindow, "Second integration window");
            await WaitForCaptureReadyAsync(recorder);
            await SendAndExpectAsync(recorder, KeyboardKey.F9, VK_F9);
            evidence.Add("PASS TwoWindows");

            var replacementButton = await ReplaceContentAndFocusAsync(
                firstNativeWindow,
                "Replacement content");
            await WaitForCaptureReadyAsync(recorder);
            await SendAndExpectAsync(recorder, KeyboardKey.F10, VK_F10);
            evidence.Add("PASS ContentReplacement");

            application.CloseWindow(secondWindow);
            await WaitUntilAsync(() => service.PlatformViewCount == 1, "second window detach");
            await FocusAsync(firstNativeWindow, replacementButton);
            await SendAndExpectAsync(recorder, KeyboardKey.F11, VK_F11);
            evidence.Add("PASS AttachDetach");

            var globalInvocationCount = 0;
            var globalRegistration = globalHotkeys.RegisterHotkey(
                "Ctrl+Alt+F6",
                () => Interlocked.Increment(ref globalInvocationCount));
            await FocusAsync(firstNativeWindow, replacementButton);
            await SendGlobalKeyAsync(VK_F6, VK_CONTROL, VK_MENU);
            await WaitUntilAsync(
                () => Volatile.Read(ref globalInvocationCount) == 1,
                "WM_HOTKEY dispatch");

            globalRegistration.Dispose();
            await SendGlobalKeyAsync(VK_F6, VK_CONTROL, VK_MENU);
            await Task.Delay(300);
            if (Volatile.Read(ref globalInvocationCount) != 1)
                throw new InvalidOperationException("Global hotkey fired after unregistration.");
            evidence.Add("PASS RegisterHotKeyUnregisterHotKeyWmHotkey");

            evidence.Add($"PASS PlatformViewCount={service.PlatformViewCount}");
            evidence.Add("INFO WindowInjection=SendInput");
            evidence.Add("RESULT PASS");
        }
        catch (Exception exception)
        {
            exitCode = 1;
            evidence.Add($"INFO NativePreviewKeyDown={Volatile.Read(ref _nativePreviewKeyDownCount)}");
            evidence.Add($"INFO NativePreviewKeyUp={Volatile.Read(ref _nativePreviewKeyUpCount)}");
            evidence.Add($"INFO ForegroundMatches={GetForegroundWindow() == _focusedWindowHandle}");
            evidence.Add($"INFO RecordedEvents={recorder?.Describe() ?? "none"}");
            evidence.Add($"RESULT FAIL {exception}");
        }

        await File.WriteAllLinesAsync(outputPath, evidence);
        Environment.Exit(exitCode);
    }

#if WINDOWS_INTEGRATION
    // Exercise real pages and routing without sending input to the desktop.
    [System.Runtime.CompilerServices.UnsafeAccessor(System.Runtime.CompilerServices.UnsafeAccessorKind.Method, Name = "HandleKeyPress")]
    private static extern void Dispatch(Core.Services.KeyHandlerService service, KeyEventArgs args);

    private static async Task VerifySetupAsync(Page page, Core.Services.KeyHandlerService service)
    {
        var setup = ((DashboardViewModel)page.BindingContext).Setup;
        if (!ReferenceEquals(page.FindByName<CaptureSetupView>("SetupView")?.BindingContext, setup))
            throw new InvalidOperationException("Setup view is not bound to its view model.");

        var id = Configuration.KeyboardPageScope.ForWindow(page.Window!).WindowId!.Value;
        setup.Capture.Execute(null);
        Dispatch(service, new KeyEventArgs { WindowId = id, Key = KeyboardKey.F9 });
        await WaitUntilAsync(() => setup.Ready, "shortcut capture");
        if (!setup.CanApply) throw new InvalidOperationException(setup.Status);
        setup.Apply.Execute(null);
        if (setup.Current != "F9") throw new InvalidOperationException(setup.Status);
        setup.Selected = "Inventory";
        if (setup.Current != "Ctrl+L") throw new InvalidOperationException("Profile inherited an override.");
        setup.Selected = "Checkout";
        if (setup.Current != "F9") throw new InvalidOperationException("Profile lost its override.");
        setup.Reset.Execute(null);
        setup.CommandId = "diagnostics.inspect";
        setup.Exchange.Export.Execute(null);
        setup.Exchange.Json = setup.Exchange.Json.Replace("Ctrl+I", "F8").Replace("Ctrl\\u002BI", "F8");
        var valid = setup.Exchange.Json;
        setup.Exchange.Json = valid.Replace("F8", "Ctrl+S");
        setup.Exchange.Preview.Execute(null);
        if (setup.Exchange.CanImport) throw new InvalidOperationException("External conflict missed.");
        if (setup.Current != "Ctrl+I") throw new InvalidOperationException("Rejected import changed a shortcut.");
        setup.Exchange.Json = KeyboardShortcutJson.Serialize(new KeyboardShortcutProfile(setup.Selected, setup.Selected,
            new Dictionary<string, string> { ["diagnostics.clear"] = "Ctrl+I", ["diagnostics.inspect"] = "Ctrl+L" }));
        setup.Exchange.Preview.Execute(null);
        setup.Exchange.Import.Execute(null);
        if (setup.Current != "Ctrl+L") throw new InvalidOperationException(setup.Exchange.Message);
        setup.Exchange.Json = valid;
        setup.Exchange.Preview.Execute(null);
        if (!setup.Exchange.CanImport) throw new InvalidOperationException(setup.Exchange.Message);
        setup.Exchange.Import.Execute(null);
        if (setup.Current != "F8") throw new InvalidOperationException(setup.Exchange.Message);
        setup.Reset.Execute(null);
        setup.CommandId = "diagnostics.clear";
        var simulator = ((DashboardViewModel)page.BindingContext).Simulator;
        simulator.Run.Execute(null);
        if (!simulator.Result.Contains("repeat reported")) throw new InvalidOperationException(simulator.Result);
        simulator.Code = "4006381333932";
        simulator.Run.Execute(null);
        if (!simulator.Result.Contains("InvalidFormat")) throw new InvalidOperationException(simulator.Result);
        simulator.Reset.Execute(null);
        setup.Calibrate.Execute(null);
        if (!setup.Busy) throw new InvalidOperationException(setup.Status);
        Dispatch(service, new KeyEventArgs { WindowId = id, Key = KeyboardKey.Escape });
        await WaitUntilAsync(() => setup.Ready, "calibration cancellation");
    }

    private static async Task VerifyWindowBindingsAsync(Page page, IKeyHandlerService service)
    {
        int left = 0, right = 0;
        var first = new Xaml.KeyboardBinding { Gesture = "F12", Command = new Command(() => left++) };
        Xaml.Keyboard.GetBindings(page).Add(first);
        var other = new ContentPage { Content = new Label { Text = "Routing test" } };
        var second = new Xaml.KeyboardBinding { Gesture = "F12", Command = new Command(() => right++) };
        Xaml.Keyboard.GetBindings(other).Add(second);
        var window = new Microsoft.Maui.Controls.Window(other);
        Application.Current!.OpenWindow(window);
        try
        {
            await WaitUntilAsync(() => other.IsLoaded && service.PlatformViewCount == 2, "second page");
            var id = Configuration.KeyboardPageScope.ForWindow(window).WindowId!.Value;
            var pipeline = (Core.Services.KeyHandlerService)service;
            Dispatch(pipeline, new KeyEventArgs { WindowId = id, Key = KeyboardKey.F12 });
            await WaitUntilAsync(() => right == 1, "second command");
            second.Gesture = "F11";
            Dispatch(pipeline, new KeyEventArgs { WindowId = id, Key = KeyboardKey.F12 });
            Dispatch(pipeline, new KeyEventArgs { WindowId = id, Key = KeyboardKey.F11 });
            await WaitUntilAsync(() => right == 2, "updated command");
            if (left != 0) throw new InvalidOperationException("Shortcut crossed windows.");
        }
        finally
        {
            Xaml.Keyboard.GetBindings(page).Remove(first);
            Application.Current.CloseWindow(window);
        }
    }
#endif

    private static void VerifyBindings(Page page, IKeyHandlerService service)
    {
        var bindings = Xaml.Keyboard.GetBindings(page);
        if (page is not MainPage main || bindings.Count != 2 || bindings[1].Command is null ||
            !ReferenceEquals(bindings[0].Command, main.ClearLogCommand))
            throw new InvalidOperationException("The page did not inherit its command binding.");

        var pipeline = (Core.Services.KeyHandlerService)service;
        var probe = new Xaml.KeyboardBinding { Gesture = "F12", Command = main.ClearLogCommand };
        bool HasProbe() => pipeline.GetRegisteredBindings().Any(item => item.Gesture.Key == KeyboardKey.F12);
        bindings.Add(probe);
        if (!HasProbe() || !ReferenceEquals(probe.BindingContext, page.BindingContext))
            throw new InvalidOperationException("The live collection did not register the shortcut.");
        var shortcuts = page.Handler!.MauiContext!.Services.GetRequiredService<IKeyboardShortcutService>();
        if (!shortcuts.TryRebind("diagnostics.clear", new KeyGesture(KeyboardKey.F10)) ||
            !pipeline.GetRegisteredBindings().Any(item => item.Gesture.Key == KeyboardKey.F10) || !HasProbe())
            throw new InvalidOperationException("Shortcut mapping did not refresh independently.");
        shortcuts.Reset();
        if (pipeline.GetRegisteredBindings().Any(item => item.Gesture.Key == KeyboardKey.F10))
            throw new InvalidOperationException("Shortcut reset retained a stale gesture.");
        bindings.Remove(probe);
        if (HasProbe() || probe.BindingContext is not null)
            throw new InvalidOperationException("The removed shortcut was retained.");
    }

    private static async Task<WinUIButton> ReplaceContentAndFocusAsync(
        MauiWinUIWindow window,
        string content)
    {
        var button = new WinUIButton { Content = content };
        button.PreviewKeyDown += (_, _) =>
            Interlocked.Increment(ref _nativePreviewKeyDownCount);
        button.PreviewKeyUp += (_, _) =>
            Interlocked.Increment(ref _nativePreviewKeyUpCount);
        window.Content = button;
        await Task.Yield();
        await FocusAsync(window, button);
        await Task.Delay(100);
        return button;
    }

    private static async Task FocusAsync(MauiWinUIWindow window, WinUIControl control)
    {
        window.Activate();
        await WaitUntilAsync(() => control.IsLoaded, "WinUI control load");

        var handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
        if (handle == 0)
            throw new InvalidOperationException("Unable to activate the WinUI integration window.");

        if (!TryActivateWindow(handle))
            throw new InvalidOperationException("Unable to move the WinUI window to the foreground.");
        _focusedWindowHandle = handle;
        await WaitUntilAsync(
            () => control.Focus(WinUIFocusState.Programmatic),
            "WinUI control focus");
    }

    private static async Task<MauiWinUIWindow> WaitForNativeWindowAsync(
        Microsoft.Maui.Controls.Window window)
    {
        MauiWinUIWindow? nativeWindow = null;
        await WaitUntilAsync(() =>
        {
            nativeWindow = window.Handler?.PlatformView as MauiWinUIWindow;
            return nativeWindow is not null;
        }, "native WinUI window");
        return nativeWindow!;
    }

    private static async Task SendAndExpectAsync(
        RuntimeRecordingHandler recorder,
        KeyboardKey key,
        byte virtualKey)
    {
        var downBefore = recorder.Count(key, KeyboardEventType.KeyDown);
        var upBefore = recorder.Count(key, KeyboardEventType.KeyUp);
        await SendWindowKeyAsync(_focusedWindowHandle, virtualKey);
        await WaitUntilAsync(
            () => recorder.Count(key, KeyboardEventType.KeyDown) == downBefore + 1
                && recorder.Count(key, KeyboardEventType.KeyUp) == upBefore + 1,
            $"{key} key-down/key-up");
        await Task.Delay(100);
        if (recorder.Count(key, KeyboardEventType.KeyDown) != downBefore + 1
            || recorder.Count(key, KeyboardEventType.KeyUp) != upBefore + 1)
        {
            throw new InvalidOperationException($"{key} was delivered more than once.");
        }
    }

    private static async Task WaitForCaptureReadyAsync(RuntimeRecordingHandler recorder)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var downBefore = recorder.Count(KeyboardKey.F7, KeyboardEventType.KeyDown);
            var upBefore = recorder.Count(KeyboardKey.F7, KeyboardEventType.KeyUp);
            await SendWindowKeyAsync(_focusedWindowHandle, VK_F7);
            await Task.Delay(100);
            if (recorder.Count(KeyboardKey.F7, KeyboardEventType.KeyDown) == downBefore + 1
                && recorder.Count(KeyboardKey.F7, KeyboardEventType.KeyUp) == upBefore + 1)
            {
                return;
            }
        }

        throw new TimeoutException("Timed out waiting for the Windows key adapter to bind the active content.");
    }

    private static async Task SendWindowKeyAsync(nint windowHandle, byte virtualKey)
    {
        if (GetForegroundWindow() != windowHandle && !TryActivateWindow(windowHandle))
            throw new InvalidOperationException("Unable to activate the WinUI window before SendInput.");

        SendKeyboardInput(virtualKey, keyUp: false);
        await Task.Delay(40);
        SendKeyboardInput(virtualKey, keyUp: true);
    }

    private static async Task SendGlobalKeyAsync(byte virtualKey, params byte[] modifiers)
    {
        foreach (var modifier in modifiers)
            SendKeyboardInput(modifier, keyUp: false);
        SendKeyboardInput(virtualKey, keyUp: false);
        await Task.Delay(40);
        SendKeyboardInput(virtualKey, keyUp: true);
        for (var index = modifiers.Length - 1; index >= 0; index--)
            SendKeyboardInput(modifiers[index], keyUp: true);
    }

    private static void SendKeyboardInput(byte virtualKey, bool keyUp)
    {
        var input = new NativeInput
        {
            Type = INPUT_KEYBOARD,
            Data = new NativeInputUnion
            {
                Keyboard = new NativeKeyboardInput
                {
                    VirtualKey = virtualKey,
                    Flags = keyUp ? KEYEVENTF_KEYUP : 0
                }
            }
        };

        if (SendInput(1, [input], Marshal.SizeOf<NativeInput>()) != 1)
        {
            throw new InvalidOperationException(
                $"SendInput failed for virtual key 0x{virtualKey:X2} with error {Marshal.GetLastWin32Error()}.");
        }
    }

    private static bool TryActivateWindow(nint windowHandle)
    {
        ShowWindow(windowHandle, SW_RESTORE);

        var currentThread = GetCurrentThreadId();
        var foregroundWindow = GetForegroundWindow();
        var foregroundThread = foregroundWindow == 0
            ? 0
            : GetWindowThreadProcessId(foregroundWindow, out _);
        var attached = foregroundThread != 0
            && foregroundThread != currentThread
            && AttachThreadInput(currentThread, foregroundThread, attach: true);

        try
        {
            // A synthetic Alt transition releases the foreground lock in desktop
            // automation sessions without changing the application shortcut state.
            SendKeyboardInput(VK_MENU, keyUp: false);
            SendKeyboardInput(VK_MENU, keyUp: true);
            BringWindowToTop(windowHandle);
            SetForegroundWindow(windowHandle);
            SetActiveWindow(windowHandle);
            return GetForegroundWindow() == windowHandle;
        }
        finally
        {
            if (attached)
                AttachThreadInput(currentThread, foregroundThread, attach: false);
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, string operation)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (condition())
                return;
            await Task.Delay(50);
        }
        throw new TimeoutException($"Timed out waiting for {operation}.");
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(
        uint inputCount,
        [In] NativeInput[] inputs,
        int inputSize);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint windowHandle);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint windowHandle, int command);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BringWindowToTop(nint windowHandle);

    [DllImport("user32.dll")]
    private static extern nint SetActiveWindow(nint windowHandle);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(
        nint windowHandle,
        out uint processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachThreadInput(
        uint sourceThreadId,
        uint targetThreadId,
        [MarshalAs(UnmanagedType.Bool)] bool attach);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeInput
    {
        public uint Type;
        public NativeInputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct NativeInputUnion
    {
        [FieldOffset(0)]
        public NativeKeyboardInput Keyboard;

        [FieldOffset(0)]
        public NativeMouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeKeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMouseInput
    {
        public int X;
        public int Y;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    private sealed class RuntimeRecordingHandler : IKeyHandler
    {
        private readonly object _lockObject = new();
        private readonly List<(KeyboardKey Key, KeyboardEventType EventType)> _events = [];

        public bool ShouldHandle(KeyEventArgs key) => key.Platform == KeyboardPlatform.Windows;

        public void HandleKey(KeyEventArgs key)
        {
            lock (_lockObject)
                _events.Add((key.Key, key.EventType));
        }

        public int Count(KeyboardKey key, KeyboardEventType eventType)
        {
            lock (_lockObject)
            {
                var count = 0;
                foreach (var recorded in _events)
                {
                    if (recorded.Key == key && recorded.EventType == eventType)
                        count++;
                }
                return count;
            }
        }

        public string Describe()
        {
            lock (_lockObject)
                return string.Join(',', _events.Select(item => $"{item.Key}:{item.EventType}"));
        }
    }
}
#endif
