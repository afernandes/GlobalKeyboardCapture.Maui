using System.Runtime.CompilerServices;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class RecognitionPropertyTests
{
    [Fact]
    public void Parse_AllValidCharactersAndModifierMasks_RoundTrips()
    {
        for (int code = 0; code <= char.MaxValue; code++)
        {
            var value = (char)code;
            if (char.IsControl(value) || char.IsSurrogate(value)) continue;
            var gesture = new KeyGesture(value, (KeyModifiers)(code % 16));
            if (!KeyGesture.TryParse(gesture.ToString(), out var parsed) || parsed != gesture)
                Assert.Fail($"Failed round trip for U+{code:X4}.");
        }
    }

    [Fact]
    public void HandleKey_SeededOverlappingPatterns_MatchesReferenceSearch()
    {
        var random = new Random(31019);
        foreach (var policy in Enum.GetValues<SequenceOverlapPolicy>())
        {
            for (var trial = 0; trial < 40; trial++)
            {
                string Generate(int length) => new(Enumerable.Range(0, length)
                    .Select(_ => (char)('A' + random.Next(3))).ToArray());
                var pattern = Generate(random.Next(2, 8));
                var input = Generate(220) + pattern + pattern;
                using var matcher = new KeySequenceHandler(new FakeTimeProvider(), policy);
                var hits = 0;
                using var token = matcher.RegisterSequence(pattern.Select(c => new KeyGesture(c)).ToArray(), () => hits++);
                foreach (var c in input) matcher.HandleKey(new KeyEventArgs { Character = c });
                var expected = Enumerable.Range(0, input.Length - pattern.Length + 1)
                    .Count(i => input.AsSpan(i, pattern.Length).SequenceEqual(pattern));
                Assert.Equal(expected, hits);
            }
        }
    }

    [Fact]
    public void HandleKey_FramesInRandomChunks_PreservesOrderAndBoundaries()
    {
        var random = new Random(812);
        var options = new KeyHandlerOptions();
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("chunks") { EndDelimiter = "XXY", MinLength = 1 });
        using var handler = new BarcodeHandler(options, new FakeTimeProvider());
        var expected = Enumerable.Range(0, 1000).Select(i => $"XX{i}X").ToArray();
        var input = string.Join("XXY", expected) + "XXY";
        var actual = new List<string>();
        handler.BarcodeScanned += (_, code) => actual.Add(code);
        for (var offset = 0; offset < input.Length;)
        {
            var size = Math.Min(random.Next(1, 20), input.Length - offset);
            handler.HandleKey(new KeyEventArgs { Text = input.Substring(offset, size) });
            offset += size;
        }
        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task Dispatch_TwoMillionEventsWithConcurrentRegistrations_PreservesStableHandler()
    {
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance);
        using var lease = service.AttachPlatformView(new object());
        var stable = new HotkeyHandler();
        var count = 0;
        using var action = stable.RegisterHotkey("A", () => count++);
        using var permanent = service.RegisterHandler(stable);
        using var barrier = new Barrier(2);
        var token = TestContext.Current.CancellationToken;
        var worker = Task.Run(() =>
        {
            barrier.SignalAndWait(token);
            for (var i = 0; i < 5000; i++)
            {
                using var scope = service.CreateScope("temporary");
                using var registration = scope.RegisterHandler(new HotkeyHandler(), new KeyboardDeviceFilter(5));
            }
        }, token);
        barrier.SignalAndWait(token);
        var key = new KeyEventArgs { Character = 'A' };
        for (var i = 0; i < 2_000_000; i++)
        {
            key.Handled = false;
            platform.Dispatch(key);
        }
        await worker;
        Assert.Equal(2_000_000, count);
        Assert.Equal(1, service.HandlerCount);
    }

    [Fact]
    public void Dispose_RepeatedWindowsAndScopes_ReleasesHandlersAndViews()
    {
        using var service = new KeyHandlerService(new EphemeralPlatform(), NullLogger<KeyHandlerService>.Instance);
        var references = Enumerable.Range(0, 300).Select(_ => Exercise(service)).ToArray();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.All(references, pair =>
        {
            Assert.False(pair.Handler.IsAlive);
            Assert.False(pair.View.IsAlive);
        });
        Assert.Equal(0, service.PlatformViewCount);
        Assert.Equal(0, service.HandlerCount);
        GC.KeepAlive(service);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Handler, WeakReference View) Exercise(KeyHandlerService service)
    {
        var view = new object();
        using var lease = service.AttachPlatformView(view);
        using var root = service.CreateScope("root");
        var child = root.CreateChildScope("modal", CaptureScopeMode.Exclusive);
        var handler = new KeyboardRecorder();
        child.RegisterHandler(handler);
        return (new WeakReference(handler), new WeakReference(view));
    }
}
