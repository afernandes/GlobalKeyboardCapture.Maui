using System.Diagnostics;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class ScopeStreamingTests : IDisposable
{
    private readonly FakePlatformKeyHandler _platform = new();
    private readonly KeyHandlerService _service;
    private readonly KeyHandlerOptions _options = new();
    private readonly IDisposable _lease;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(3);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ScopeStreamingTests()
    {
        _service = new KeyHandlerService(_platform, NullLogger<KeyHandlerService>.Instance);
        _lease = _service.AttachPlatformView(new object());
        _options.BarcodeProfiles.Add(new BarcodeScannerProfile("A") { EndDelimiter = "!", MinLength = 2, InterCharacterTimeout = Limit });
    }

    private void Send(string text, int device = 1, long? timestamp = null) =>
        _platform.Dispatch(new KeyEventArgs { Text = text, Device = new(device), InputTimestamp = timestamp });

    [Theory]
    [InlineData(ScopeInterruptionPolicy.ResetPartialInput, "CD")]
    [InlineData(ScopeInterruptionPolicy.Preserve, "ABCD")]
    public async Task ReadAsync_ExclusiveRoute_RespectsPolicy(ScopeInterruptionPolicy policy, string expected)
    {
        _options.ScopeInterruption = policy;
        var platform = new FakePlatformKeyHandler();
        using var service = new KeyHandlerService(platform, NullLogger<KeyHandlerService>.Instance, _options);
        using var lease = service.AttachPlatformView(new object());
        using var parent = service.CreateScope();
        var read = new BarcodeReader(service, _options).ReadAsync(Limit, Token);
        void Dispatch(string text) => platform.Dispatch(new KeyEventArgs { Text = text });
        Dispatch("AB");
        using (parent.CreateChildScope("modal", CaptureScopeMode.Exclusive))
            Dispatch("hidden!");
        Dispatch("CD!");
        (await read).Value.Should().Be(expected);
    }

    [Fact]
    public void IsEnabled_SharedHandler_ResetsOnlyMatchingSource()
    {
        using var first = _service.CreateScope(new KeyboardDeviceFilter(1));
        using var second = _service.CreateScope(new KeyboardDeviceFilter(2));
        using var handler = new BarcodeHandler(_options);
        var values = new List<string>();
        handler.BarcodeScanned += (_, text) => values.Add(text);
        using var a = first.RegisterHandler(handler);
        using var b = second.RegisterHandler(handler);
        Send("AA");
        Send("XX", 2);
        first.IsEnabled = false;
        first.IsEnabled = true;
        Send("YY!", 2);
        Send("BB!");
        values.Should().Equal("XXYY", "BB");
    }

    [Fact]
    public void CreateChildScope_ExclusiveRoute_InterruptsSequence()
    {
        using var parent = _service.CreateScope();
        using var sequence = new KeySequenceHandler();
        var count = 0;
        using var token = sequence.RegisterSequence(["A", "B"], () => count++, Limit);
        using var registration = parent.RegisterHandler(sequence);
        void Press(char c) => _platform.Dispatch(new KeyEventArgs { Character = c });
        Press('A');
        parent.CreateChildScope("modal", CaptureScopeMode.Exclusive).Dispose();
        Press('B');
        count.Should().Be(0);
        Press('A');
        Press('B');
        count.Should().Be(1);
    }

    [Fact]
    public void Constructor_ForeignScope_RejectsOwnership()
    {
        using var other = new KeyHandlerService(new FakePlatformKeyHandler(), NullLogger<KeyHandlerService>.Instance);
        using var scope = other.CreateScope();
        Action create = () => new BarcodeReader(_service, _options, scope: scope);
        create.Should().Throw<ArgumentException>();
    }

    [Fact]
    public async Task ReadAsync_ProfileSelection_EndsOnlyForMatchingDevice()
    {
        var devices = new KeyboardDeviceRegistry();
        devices.Update(new(1));
        devices.Update(new(2));
        _options.BarcodeProfiles[0].DeviceId = 2;
        var reader = new BarcodeReader(_service, _options, devices);
        var pending = reader.ReadAsync(Limit, Token);
        devices.Remove(1);
        pending.IsCompleted.Should().BeFalse();
        devices.Remove(2);
        (await pending).Status.Should().Be(BarcodeReadStatus.DeviceDisconnected);
        using var scope = _service.CreateScope(new KeyboardDeviceFilter(1));
        var incompatible = new BarcodeReader(_service, _options, devices, scope);
        await Assert.ThrowsAsync<ArgumentException>(() => incompatible.ReadAsync(Limit, Token));
    }

    [Fact]
    public async Task ReadAsync_AlternativeDeviceConnected_ContinuesOnRemainingScanner()
    {
        var devices = new KeyboardDeviceRegistry();
        devices.Update(new(1));
        devices.Update(new(2));
        _options.BarcodeProfiles[0].DeviceId = 1;
        _options.BarcodeProfiles.Add(new BarcodeScannerProfile("B") { DeviceId = 2, MinLength = 2, EndDelimiter = "!" });
        var pending = new BarcodeReader(_service, _options, devices).ReadAsync(Limit, Token);
        devices.Remove(1);
        pending.IsCompleted.Should().BeFalse();
        Send("AB!", 2);
        (await pending).Value.Should().Be("AB");
    }

    [Fact]
    public async Task ReadAsync_ExclusiveRouteForAnotherDevice_KeepsPartialInput()
    {
        using var parent = _service.CreateScope();
        var read = new BarcodeReader(_service, _options).ReadAsync(Limit, Token);
        Send("AB");
        using (parent.CreateChildScope("other", CaptureScopeMode.Exclusive, new KeyboardDeviceFilter(2)))
            Send("XX!", 2);
        Send("CD!");
        (await read).Value.Should().Be("ABCD");
    }

    [Fact]
    public async Task ReadAsync_OneExpiredProfile_StillAcceptsSlowerProfile()
    {
        _options.BarcodeProfiles[0].InterCharacterTimeout = TimeSpan.FromMilliseconds(100);
        _options.BarcodeProfiles.Add(new BarcodeScannerProfile("slow") { EndDelimiter = "!", InterCharacterTimeout = Limit, MinLength = 3 });
        var pending = new BarcodeReader(_service, _options).ReadAsync(Limit, Token);
        Send("AB", 1, Stopwatch.Frequency);
        Send("C!", 1, Stopwatch.Frequency * 2);
        (await pending).Value.Should().Be("ABC");
    }

    [Fact]
    public async Task ReadAsync_FailingSiblingProfiles_ReportsOneFrameAndBothDiagnostics()
    {
        _options.BarcodeProfiles.Add(new BarcodeScannerProfile("B") { EndDelimiter = "!", MinLength = 3 });
        using var handler = new BarcodeHandler(_options);
        var rejected = 0;
        handler.ScanRejected += (_, _) => rejected++;
        handler.HandleKey(new KeyEventArgs { Text = "X!" });
        rejected.Should().Be(2);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Token);
        deadline.CancelAfter(Limit);
        await using var stream = new BarcodeReader(_service, _options)
            .ReadAllAsync(deadline.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        var first = stream.MoveNextAsync();
        Send("X!ABC!");
        (await first).Should().BeTrue();
        stream.Current.Status.Should().Be(BarcodeReadStatus.Rejected);
        (await stream.MoveNextAsync()).Should().BeTrue();
        stream.Current.Value.Should().Be("ABC");
    }

    [Fact]
    public void RegisterHandlers_DuplicatesAndDisposal_PreservesExistingOwnerAndOrder()
    {
        using var scope = _service.CreateScope();
        var order = new List<int>();
        var existing = new RecordingKeyHandler(onHandle: _ => order.Add(0));
        using var original = scope.RegisterHandler(existing);
        var token = scope.RegisterHandlers(batch =>
        {
            batch.Add(existing);
            batch.Add(new RecordingKeyHandler(onHandle: _ => order.Add(1)), 10);
            batch.Add(new RecordingKeyHandler(onHandle: _ => order.Add(2)), 10);
        });
        Send("A");
        token.Dispose();
        token.Dispose();
        Send("B");
        order.Should().Equal(1, 2, 0, 0);
    }

    [Fact]
    public void RegisterHandlers_IndexedBatch_MergesGenericAndDevicePriorities()
    {
        using var scope = _service.CreateScope();
        var calls = new List<int>();
        using var token = scope.RegisterHandlers(batch =>
        {
            for (var i = 0; i < 40; i++)
            {
                var index = i;
                batch.Add(new RecordingKeyHandler(onHandle: _ => calls.Add(index)), i, new(i % 8));
            }
            batch.Add(new RecordingKeyHandler(onHandle: _ => calls.Add(-1)), 20);
        });
        Send("A", 1);
        calls.Should().Equal(33, 25, -1, 17, 9, 1);
        calls.Clear();
        Send("B", 42);
        calls.Should().Equal(-1);
    }

    [Fact]
    public async Task SuspendCapture_BlockingCancellation_DrainsDuringAsyncDisposal()
    {
        using var handler = new BlockingCancellationHandler();
        using var registration = _service.RegisterHandler(handler);
        Send("A");
        await handler.Started.Task.WaitAsync(Limit, Token);
        var pause = Task.Run(_service.SuspendCapture, Token);
        try
        {
            await handler.Entered.Task.WaitAsync(Limit, Token);
            using var suspended = await pause.WaitAsync(Limit, Token);
            var shutdown = _service.DisposeAsync().AsTask();
            shutdown.IsCompleted.Should().BeFalse();
            handler.Release.Set();
            await shutdown.WaitAsync(Limit, Token);
        }
        finally { handler.Release.Set(); }
    }

    public void Dispose()
    {
        _lease.Dispose();
        _service.Dispose();
    }
}
