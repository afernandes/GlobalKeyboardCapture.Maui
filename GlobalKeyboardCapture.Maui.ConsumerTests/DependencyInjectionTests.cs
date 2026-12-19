using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GlobalKeyboardCapture.Maui.ConsumerTests;

public sealed class DependencyInjectionTests
{
    [Fact]
    public async Task AddKeyboardHandling_InterfacesDeConsulta_CompartilhamInstanciaELifetime()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddKeyboardHandling();
        await using var provider = services.BuildServiceProvider();
        var devices = provider.GetRequiredService<IKeyboardDeviceService>();
        Assert.False(devices.IsSupported);
        Assert.Empty(devices.Devices);
        var pipeline = provider.GetRequiredService<IKeyHandlerService>();
        var reader = provider.GetRequiredService<Handlers.BarcodeReader>();
        Assert.NotSame(reader, provider.GetRequiredService<Handlers.BarcodeReader>());
        var read = await reader.ReadAsync(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.Equal(Handlers.BarcodeReadStatus.Unavailable, read.Status);
        var state = provider.GetRequiredService<IKeyboardCaptureStateProvider>();
        var inspector = provider.GetRequiredService<IKeyboardBindingInspector>();
        Assert.Same(pipeline, state);
        Assert.Same(pipeline, inspector);
        Assert.Same(pipeline, provider.GetRequiredService<IKeyboardBindingCatalog>());
        Assert.Same(pipeline, provider.GetRequiredService<IKeyboardHealth>());
        Assert.Same(pipeline, provider.GetRequiredService<IKeyboardHealthDetails>());
        Assert.Same(pipeline, provider.GetRequiredService<IKeyboardRouting>());
        Assert.Same(pipeline, provider.GetRequiredService<IKeyboardConflictQueries>());
        Assert.Same(provider.GetRequiredService<IKeyboardShortcutProfiles>(), provider.GetRequiredService<IKeyboardProfileImport>());
        Assert.Same(provider.GetRequiredService<IKeyboardShortcutService>(), provider.GetRequiredService<IKeyboardShortcutProfiles>());
        Assert.Same(pipeline, provider.GetRequiredService<KeyHandlerService>());
        Assert.False(state.CaptureState.IsCapturing);
        Assert.Empty(inspector.GetBindingConflicts());
        await provider.DisposeAsync();
        Assert.False(state.CaptureState.IsEnabled);
        Assert.Empty(inspector.GetBindingConflicts());
    }

    [Fact]
    public async Task AddKeyboardHandling_WithoutWindow_ResolvesShortcutsAndReportsUnavailable()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddKeyboardHandling(options => options.Shortcuts.Add("clear", "Ctrl+L"));
        await using var provider = services.BuildServiceProvider();
        var shortcuts = provider.GetRequiredService<IKeyboardShortcutService>();
        Assert.True(shortcuts.TryRebind("clear", new(KeyboardKey.F2)));
        Assert.Equal("F2", provider.GetRequiredService<IKeyboardShortcutService>().Export()["clear"]);
        var reader = provider.GetRequiredService<Handlers.KeyGestureReader>();
        var calibration = provider.GetRequiredService<Handlers.ScannerCalibrationService>();
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(GestureCaptureStatus.Unavailable, (await reader.CaptureAsync(cancellationToken: token)).Status);
        Assert.Equal(GestureCaptureStatus.Unavailable, (await calibration.CalibrateAsync(cancellationToken: token)).Status);
    }

    [Fact]
    public async Task AddKeyboardHandling_OptionsMutatedBeforeResolution_UsesOriginalProfile()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var profile = new BarcodeScannerProfile("scanner") { MinLength = 1 };
        profile.TerminatorCharacters.Add('!');
        services.AddKeyboardHandling(options => options.BarcodeProfiles.Add(profile));
        profile.TerminatorCharacters.Clear();
        profile.MinLength = 20;

        await using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<KeyHandlerOptions>();
        Assert.Equal(FocusInterruptionPolicy.Preserve, options.FocusInterruption);
        options.BarcodeProfiles.Clear();
        using var handler = provider.GetRequiredService<KeyboardHandlerFactory>().CreateBarcodeHandler();
        string? scan = null;
        handler.BarcodeScanned += (_, value) => scan = value;
        handler.HandleKey(new KeyEventArgs { Text = "A!" });
        Assert.Equal("A", scan);
    }

    [Fact]
    public void AddKeyboardHandling_InvalidSettings_RejectsBeforeResolution()
    {
        var services = new ServiceCollection();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            services.AddKeyboardHandling(options => options.AsyncQueueCapacity = 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            services.AddKeyboardHandling(options => options.FocusInterruption = (FocusInterruptionPolicy)99));
    }
}
