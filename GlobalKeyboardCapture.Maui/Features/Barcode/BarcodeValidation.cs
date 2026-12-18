namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Optional numeric format and modulo-10 check. Does not identify symbology.</summary>
public enum BarcodeValidation
{
    /// <summary>No built-in format constraint.</summary>
    None,
    /// <summary>Require 8, 12, 13 or 14 digits with a valid GTIN check digit.</summary>
    Gtin,
    /// <summary>Require an eight-digit GTIN.</summary>
    Ean8,
    /// <summary>Require a twelve-digit GTIN.</summary>
    UpcA,
    /// <summary>Require a thirteen-digit GTIN.</summary>
    Ean13,
    /// <summary>Require a fourteen-digit GTIN.</summary>
    Gtin14
}
