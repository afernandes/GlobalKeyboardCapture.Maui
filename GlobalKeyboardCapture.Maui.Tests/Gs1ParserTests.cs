using GlobalKeyboardCapture.GS1;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;
using GlobalKeyboardCapture.Maui.Handlers;
using GlobalKeyboardCapture.Maui.Tests.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace GlobalKeyboardCapture.Maui.Tests;

public sealed class Gs1ParserTests
{
    private const string Product = "0109506000134352";

    [Fact]
    public void Parse_ScannerFrame_PreservesAimSeparatorAndLeadingZero()
    {
        const string raw = "]d2" + Product + "1728020010LOT-2\u001D21A009";
        var options = new KeyHandlerOptions();
        options.BarcodeProfiles.Add(new BarcodeScannerProfile("retail") { EndDelimiter = "\r" });
        using var scanner = new BarcodeHandler(options);
        Gs1Result? result = null;
        scanner.ScanCompleted += (_, scan) => result = new Gs1Parser().Parse(scan.RawValue);
        scanner.HandleKey(new KeyEventArgs { Text = raw + "\r" });
        Assert.NotNull(result);
        Assert.True(result.IsValid);
        Assert.Equal(raw, result.RawValue);
        Assert.Equal("]d2", result.SymbologyIdentifier);
        Assert.Equal("09506000134352", result.Gtin);
        Assert.Equal("LOT-2", result.BatchNumber);
        Assert.Equal("A009", result.SerialNumber);
        Assert.Equal(new DateOnly(2028, 2, 29), result.ExpirationDate);
    }

    [Theory]
    [InlineData("", Gs1Error.Empty)]
    [InlineData("]C0" + Product, Gs1Error.UnsupportedSymbology)]
    [InlineData("0109506000134351", Gs1Error.InvalidCheckDigit)]
    [InlineData(Product + "17270229", Gs1Error.InvalidExpiration)]
    [InlineData(Product + "10ABC\u001D10XYZ", Gs1Error.DuplicateIdentifier)]
    [InlineData(Product + "21012345678901234567890", Gs1Error.InvalidLength)]
    [InlineData(Product + "10A B", Gs1Error.InvalidCharacter)]
    [InlineData("10ABC", Gs1Error.MissingGtin)]
    [InlineData(Product + "11121122", Gs1Error.UnsupportedIdentifier)]
    public void Parse_InvalidElement_ReturnsDiagnosticWithoutPartialData(string raw, Gs1Error expected)
    {
        var result = new Gs1Parser().Parse(raw);
        Assert.Equal(expected, result.Error);
        Assert.Null(result.Gtin);
        Assert.Equal(raw, result.RawValue);
        Assert.InRange(result.ErrorOffset, 0, raw.Length);
    }
}
