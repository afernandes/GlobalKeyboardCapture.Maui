namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Stateless, fast transformation. Runs synchronously during recognition. Do not reenter the scanner.</summary>
public interface IBarcodeTransformation
{
    /// <summary>Transform the current value. Return null to reject it.</summary>
    string? Transform(string value);
}
