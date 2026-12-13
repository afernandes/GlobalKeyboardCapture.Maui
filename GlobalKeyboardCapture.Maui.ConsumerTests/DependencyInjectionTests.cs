using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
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
        var state = provider.GetRequiredService<IKeyboardCaptureStateProvider>();
        var inspector = provider.GetRequiredService<IKeyboardBindingInspector>();
        Assert.Same(pipeline, state);
        Assert.Same(pipeline, inspector);
        Assert.Same(pipeline, provider.GetRequiredService<KeyHandlerService>());
        Assert.False(state.CaptureState.IsCapturing);
        Assert.Empty(inspector.GetBindingConflicts());
        await provider.DisposeAsync();
        Assert.False(state.CaptureState.IsEnabled);
        Assert.Empty(inspector.GetBindingConflicts());
    }
}
