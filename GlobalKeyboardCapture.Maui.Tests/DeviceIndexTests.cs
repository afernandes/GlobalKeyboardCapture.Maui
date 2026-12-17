using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class DeviceIndexTests
{
    [Fact]
    public void Select_OddCountBelowHalfFiltered_KeepsLinearSnapshot()
    {
        var registry = new HandlerRegistry();
        for (var i = 0; i < 33; i++)
        {
            registry.GetOrAdd(new KeyboardRecorder(), 0, null,
                i < 16 ? new KeyboardDeviceFilter(i % 2) : null, out _);
        }
        Assert.Same(registry.Snapshot, registry.Select(0));
        registry.GetOrAdd(new KeyboardRecorder(), 0, null, new KeyboardDeviceFilter(1), out _);
        Assert.Equal(25, registry.Select(0).Length);
    }

    [Fact]
    public void Select_MixedFiltersAndChurn_PreservesLinearOrder()
    {
        var registry = new HandlerRegistry();
        var random = new Random(145);
        for (var i = 0; i < 250; i++)
        {
            registry.GetOrAdd(new KeyboardRecorder(), random.Next(5), null,
                i % 7 == 0 ? null : new KeyboardDeviceFilter(i % 8), out _);
        }
        for (var cycle = 0; cycle < 12; cycle++)
        {
            foreach (var id in new int?[] { null, 0, 1, 7, 19 })
            {
                var key = new KeyEventArgs { Device = id.HasValue ? new(id.Value) : null };
                var expected = registry.Snapshot.Where(r => r.DeviceFilter?.Matches(key) != false).Select(r => r.Id);
                var actual = registry.Select(id).Where(r => r.DeviceFilter?.Matches(key) != false).Select(r => r.Id);
                Assert.Equal(expected, actual);
            }
            if (cycle == 0) Assert.True(registry.Select(1).Length < registry.Snapshot.Length);
            foreach (var entry in registry.Snapshot.Take(20)) entry.Active = false;
            registry.RemoveInactive();
        }
    }
}
