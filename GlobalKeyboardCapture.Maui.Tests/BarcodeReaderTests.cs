using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class BarcodeReaderTests : IDisposable
{
    private readonly FakePlatformKeyHandler _platform = new();
    private readonly KeyHandlerService _service;
    private readonly KeyHandlerOptions _options = new();
    private readonly IDisposable _lease;
    private readonly TimeSpan _timeout = TimeSpan.FromSeconds(3);

    public BarcodeReaderTests()
    {
        _service = new KeyHandlerService(_platform, NullLogger<KeyHandlerService>.Instance);
        _lease = _service.AttachPlatformView(new object());
        _options.BarcodeProfiles.Add(new BarcodeScannerProfile("test") { EndDelimiter = "!", MinLength = 2 });
    }

    private void Send(string text) => _platform.Dispatch(new KeyEventArgs { Text = text, Device = new(42) });

    [Fact]
    public async Task ReadAsync_CanceledPartialFrame_DoesNotReachNextRead()
    {
        var reader = new BarcodeReader(_service, _options);
        using var cancel = new CancellationTokenSource();
        var first = reader.ReadAsync(_timeout, cancel.Token);
        Send("AB");
        cancel.Cancel();
        (await first).Status.Should().Be(BarcodeReadStatus.Canceled);
        Send("late!");
        var next = reader.ReadAsync(_timeout, TestContext.Current.CancellationToken);
        Send("CD!");
        (await next).Value.Should().Be("CD");
    }

    [Fact]
    public async Task ReadAsync_DifferentTerminalStates_ReportsReason()
    {
        var reader = new BarcodeReader(_service, _options);
        (await reader.ReadAsync(TimeSpan.FromMilliseconds(20), TestContext.Current.CancellationToken)).Status.Should().Be(BarcodeReadStatus.Timeout);
        var read = reader.ReadAsync(_timeout, TestContext.Current.CancellationToken);
        Send("X!");
        (await read).Status.Should().Be(BarcodeReadStatus.Rejected);
        using var scope = _service.CreateScope();
        var scoped = new BarcodeReader(_service, _options, scope: scope).ReadAsync(_timeout, TestContext.Current.CancellationToken);
        scope.Dispose();
        (await scoped).Status.Should().Be(BarcodeReadStatus.ScopeEnded);
        var devices = new KeyboardDeviceRegistry();
        devices.Update(new(42));
        using var parent = _service.CreateScope(new KeyboardDeviceFilter(42), "parent");
        using var child = parent.CreateChildScope("child");
        var selected = new BarcodeReader(_service, _options, devices, child);
        var disconnected = selected.ReadAsync(_timeout, TestContext.Current.CancellationToken);
        devices.Remove(42);
        (await disconnected).Status.Should().Be(BarcodeReadStatus.DeviceDisconnected);
        var active = reader.ReadAsync(_timeout, TestContext.Current.CancellationToken);
        _lease.Dispose();
        (await active).Status.Should().Be(BarcodeReadStatus.Unavailable);
        (await reader.ReadAsync(_timeout, TestContext.Current.CancellationToken)).Status.Should().Be(BarcodeReadStatus.Unavailable);
    }

    [Fact]
    public async Task ReadAllAsync_SlowConsumer_DrainsInOrderThenSignalsOverflow()
    {
        var reader = new BarcodeReader(_service, _options);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(_timeout);
        await using var stream = reader.ReadAllAsync(limit.Token, 2).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        var first = stream.MoveNextAsync();
        Send("AA!");
        (await first).Should().BeTrue();
        stream.Current.Value.Should().Be("AA");
        Send("BB!CC!DD!");
        foreach (var expected in new[] { "BB", "CC" })
        {
            (await stream.MoveNextAsync()).Should().BeTrue();
            stream.Current.Value.Should().Be(expected);
            stream.Current.Scan!.Device!.Id.Should().Be(42);
        }
        (await stream.MoveNextAsync()).Should().BeTrue();
        stream.Current.Status.Should().Be(BarcodeReadStatus.Overflow);
        (await stream.MoveNextAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task ReadAllAsync_MixedFramesInOneEvent_PreservesOrderAndReleasesOnBreak()
    {
        var reader = new BarcodeReader(_service, _options);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(_timeout);
        await using (var stream = reader.ReadAllAsync(limit.Token).GetAsyncEnumerator(limit.Token))
        {
            var first = stream.MoveNextAsync();
            Send("X!AB!");
            (await first).Should().BeTrue();
            stream.Current.Status.Should().Be(BarcodeReadStatus.Rejected);
            (await stream.MoveNextAsync()).Should().BeTrue();
            stream.Current.Value.Should().Be("AB");
        }
        var read = reader.ReadAsync(_timeout, limit.Token);
        Send("CD!");
        (await read).Value.Should().Be("CD");
    }

    [Fact]
    public async Task ReadAsync_SecondProfileAcceptsSameDelimiter_ReturnsSuccess()
    {
        _options.BarcodeProfiles.Add(new BarcodeScannerProfile("short") { EndDelimiter = "!", MinLength = 1 });
        var reader = new BarcodeReader(_service, _options);
        var pending = reader.ReadAsync(_timeout, TestContext.Current.CancellationToken);
        Send("X!");
        var result = await pending;
        result.Status.Should().Be(BarcodeReadStatus.Success);
        result.Scan!.ProfileName.Should().Be("short");
    }

    public void Dispose()
    {
        _lease.Dispose();
        _service.Dispose();
    }
}
