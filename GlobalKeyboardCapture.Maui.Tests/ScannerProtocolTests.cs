using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class ScannerProtocolTests
{
    [Theory]
    [InlineData(10, true)]
    [InlineData(90, false)]
    [InlineData(160, false)]
    public void HandleKey_BufferedNativeEvents_UsesActualInputIntervals(int intervalMs, bool accepted)
    {
        var profile = new BarcodeScannerProfile("burst")
        {
            MinLength = 5,
            InterCharacterTimeout = TimeSpan.FromMilliseconds(150),
            MaxAverageInterCharacterDelay = TimeSpan.FromMilliseconds(80)
        };
        using var scanner = new BarcodeHandler(new KeyHandlerOptions { BarcodeProfiles = { profile } });
        var frequency = TimeProvider.System.TimestampFrequency;
        var start = TimeProvider.System.GetTimestamp() - frequency * 2;
        BarcodeScanResult? result = null;
        scanner.ScanCompleted += (_, scan) => result = scan;
        for (int i = 0; i < 5; i++)
        {
            var key = new KeyEventArgs { Character = (char)('1' + i), InputTimestamp = start + i * intervalMs * frequency / 1000 };
            scanner.HandleKey(key);
            Assert.Null(key.CreateSnapshot().InputTimestamp);
        }
        scanner.HandleKey(new KeyEventArgs { Key = KeyboardKey.Enter, InputTimestamp = start + 5 * intervalMs * frequency / 1000 });
        Assert.Equal(accepted, result is not null);
        if (accepted)
        {
            Assert.Equal("12345", result!.Value);
            Assert.Equal(TimeSpan.FromMilliseconds(4 * intervalMs), result.Duration);
        }
    }

    [Fact]
    public void HandleKey_ShiftedTerminator_UsesLayoutText()
    {
        var profile = new BarcodeScannerProfile("symbol") { MinLength = 1 };
        profile.TerminatorCharacters.Add('!');
        using var parser = new BarcodeHandler(new KeyHandlerOptions { BarcodeProfiles = { profile } }, new FakeTimeProvider());
        BarcodeScanResult? result = null;
        parser.ScanCompleted += (_, scan) => result = scan;
        parser.HandleKey(new KeyEventArgs { Text = "a" });
        var end = new KeyEventArgs { Character = '1', Text = "!", ShiftKey = true };
        parser.HandleKey(end);
        Assert.True(end.Handled);
        Assert.Equal("a", result!.Value);
        Assert.Equal('!', result.TerminatorCharacter);
    }

    [Fact]
    public void HandleKey_InterleavedWindows_IsolatesFramesAndReportsRejections()
    {
        var profile = new BarcodeScannerProfile("framed")
        {
            StartCharacter = '\u0002',
            EndDelimiter = "\r\n",
            MinLength = 2,
            MaxLength = 3
        };
        using var parser = new BarcodeHandler(new KeyHandlerOptions { BarcodeProfiles = { profile } }, new FakeTimeProvider());
        var scans = new List<string>();
        var errors = new List<ScanRejectionReason>();
        parser.ScanCompleted += (_, scan) => scans.Add($"{scan.WindowId}/{scan.Value}");
        parser.ScanRejected += (_, rejection) => errors.Add(rejection.Reason);
        parser.HandleKey(new KeyEventArgs { Text = "ignore\u0002ABC\r", WindowId = 1 });
        parser.HandleKey(new KeyEventArgs { Text = "\u0002XY\r\n\u0002Z\r\n\u0002LONG\r\n", WindowId = 2 });
        parser.HandleKey(new KeyEventArgs { Text = "\n", WindowId = 1 });
        Assert.Equal(new[] { "2/XY", "1/ABC" }, scans);
        Assert.Equal(new[] { ScanRejectionReason.TooShort, ScanRejectionReason.TooLong }, errors);
    }

    [Fact]
    public void HandleKey_ReconnectedDevice_DoesNotCompletePreviousFrame()
    {
        using var parser = new BarcodeHandler(new KeyHandlerOptions { MinBarcodeLength = 1 }, new FakeTimeProvider());
        var device = new KeyboardDeviceInfo(1) { ConnectionId = 1 };
        parser.HandleKey(new KeyEventArgs { Text = "ABC", Device = device });
        var terminator = new KeyEventArgs { Key = KeyboardKey.Enter, Device = device with { ConnectionId = 2 } };
        parser.HandleKey(terminator);
        Assert.False(terminator.Handled);
    }

    [Fact]
    public void HandleKey_OverlappingDelimiter_PreservesNonMatchingPrefix()
    {
        var profile = new BarcodeScannerProfile("overlap") { MinLength = 1, EndDelimiter = "AAB" };
        using var parser = new BarcodeHandler(new KeyHandlerOptions { BarcodeProfiles = { profile } }, new FakeTimeProvider());
        string? result = null;
        parser.BarcodeScanned += (_, value) => result = value;
        parser.HandleKey(new KeyEventArgs { Text = "XAAAB" });
        Assert.Equal("XA", result);
    }

    [Fact]
    public void HandleKey_FixedLengthWithDescriptor_OnlyAcceptsMatchingDevice()
    {
        var profile = new BarcodeScannerProfile("fixed") { FixedLength = 2, MinLength = 2, DeviceDescriptor = "usb" };
        using var parser = new BarcodeHandler(new KeyHandlerOptions { BarcodeProfiles = { profile } }, new FakeTimeProvider());
        var values = new List<string>();
        parser.BarcodeScanned += (_, value) => values.Add(value);
        parser.HandleKey(new KeyEventArgs { Text = "AB" });
        parser.HandleKey(new KeyEventArgs { Text = "1234", Device = new(1, descriptor: "USB") });
        Assert.Equal(new[] { "12", "34" }, values);
    }
}
