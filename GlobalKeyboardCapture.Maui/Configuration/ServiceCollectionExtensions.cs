using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using Microsoft.Extensions.Logging;

namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Provides dependency-injection registration for keyboard capture services.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers the keyboard pipeline and its built-in handlers.</summary>
    /// <param name="services">The application service collection.</param>
    /// <param name="configure">An optional callback that configures capture behavior.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddKeyboardHandling(
        this IServiceCollection services,
        Action<KeyHandlerOptions>? configure = null)
    {
        var options = new KeyHandlerOptions();
        configure?.Invoke(options);

        // Keep the public options object available for inspection. Runtime factories close
        // over a private, validated copy so late application changes cannot split the pipeline.
        var configured = options;
        options = configured.Copy();
        var settings = options.Snapshot();
        var profiles = ProfileSnapshot.Compile(options);
        services.AddSingleton(configured);
        var shortcuts = new KeyboardShortcutService(options.Shortcuts);
        services.AddSingleton<IKeyboardShortcutService>(shortcuts);
        services.AddSingleton<IKeyboardShortcutProfiles>(shortcuts);
        services.AddSingleton<IKeyboardProfileImport>(shortcuts);
        services.AddSingleton<IKeyboardHealthDetails>(provider => provider.GetRequiredService<KeyHandlerService>());
        services.AddSingleton<IKeyboardHealth>(provider => provider.GetRequiredService<KeyHandlerService>());
        services.AddSingleton<IKeyboardConflictQueries>(provider => provider.GetRequiredService<KeyHandlerService>());
        services.AddSingleton<IKeyboardRouting>(provider => provider.GetRequiredService<KeyHandlerService>());
        services.AddSingleton<IKeyboardBindingCatalog>(provider => provider.GetRequiredService<KeyHandlerService>());
        services.AddSingleton(provider => new KeyboardHandlerFactory(
            settings, profiles, provider.GetRequiredService<ILogger<KeyboardHandlerFactory>>()));
        services.AddSingleton(provider =>
        {
            var service = new KeyHandlerService(provider.GetRequiredService<IPlatformKeyHandler>(),
                provider.GetRequiredService<ILogger<KeyHandlerService>>(), options);
            service.ObserveDevices(provider.GetRequiredService<IKeyboardDeviceService>());
            return service;
        });
        services.AddSingleton<IKeyHandlerService>(provider => provider.GetRequiredService<KeyHandlerService>());
        services.AddSingleton<IKeyboardCaptureStateProvider>(provider => provider.GetRequiredService<KeyHandlerService>());
        services.AddSingleton<IKeyboardBindingInspector>(provider => provider.GetRequiredService<KeyHandlerService>());
        services.AddTransient<KeyGestureReader>();
        services.AddTransient<ScannerCalibrationService>();
        services.AddTransient(provider => new Handlers.BarcodeReader(
            provider.GetRequiredService<IKeyHandlerService>(), profiles,
            provider.GetRequiredService<IKeyboardDeviceService>(), null, null));
        services.AddTransient(provider => provider.GetRequiredService<KeyboardHandlerFactory>().CreateBarcodeHandler());
        services.AddTransient(provider => provider.GetRequiredService<KeyboardHandlerFactory>().CreateHotkeyHandler());
        services.AddTransient(provider => provider.GetRequiredService<KeyboardHandlerFactory>().CreateSequenceHandler());

#if ANDROID
        services.AddSingleton<AndroidKeyboardMonitor>();
        services.AddSingleton<IKeyboardDeviceService>(provider => provider.GetRequiredService<AndroidKeyboardMonitor>().Registry);
#else
        services.AddSingleton<IKeyboardDeviceService>(_ => new KeyboardDeviceRegistry());
#endif

#if WINDOWS
        services.AddSingleton<IPlatformKeyHandler>(provider => new WindowsKeyHandler(options));
        services.AddSingleton<WindowsGlobalHotkeyService>();
        services.AddSingleton<IGlobalHotkeyService>(provider => provider.GetRequiredService<WindowsGlobalHotkeyService>());
        services.AddSingleton<IPlatformViewLifecycleSink>(provider => provider.GetRequiredService<WindowsGlobalHotkeyService>());
#elif ANDROID
        services.AddSingleton<IPlatformKeyHandler>(provider => new AndroidKeyHandler(options, provider.GetRequiredService<AndroidKeyboardMonitor>()));
        services.AddSingleton<IGlobalHotkeyService, UnsupportedGlobalHotkeyService>();
#elif IOS || MACCATALYST
        services.AddSingleton<IPlatformKeyHandler>(provider => new AppleKeyHandler(options));
        services.AddSingleton<IGlobalHotkeyService, UnsupportedGlobalHotkeyService>();
#else
        services.AddSingleton<IPlatformKeyHandler, NoOpPlatformKeyHandler>();
        services.AddSingleton<IGlobalHotkeyService, UnsupportedGlobalHotkeyService>();
#endif

        services.AddSingleton<ILifecycleHandler>(provider => new KeyHandlerLifecycleHandler(
            provider.GetRequiredService<IKeyHandlerService>(),
            provider.GetServices<IPlatformViewLifecycleSink>()));

        return services;
    }
}
