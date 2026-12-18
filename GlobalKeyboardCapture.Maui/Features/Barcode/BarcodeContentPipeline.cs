using GlobalKeyboardCapture.Maui.Core.Execution;

namespace GlobalKeyboardCapture.Maui.Configuration;

internal sealed class BarcodeContentPipeline
{
    private readonly IBarcodeTransformation[] _steps;
    private readonly Func<string, bool>[] _checks;
    private readonly BarcodeValidation _format;

    internal BarcodeContentPipeline(BarcodeScannerProfile profile)
    {
        _format = profile.Validation;
        _steps = profile.Transformations.ToArray();
        _checks = profile.Validators.ToArray();
        if (!Enum.IsDefined(_format) || Array.Exists(_steps, x => x is null) || Array.Exists(_checks, x => x is null))
            throw new ArgumentException("Invalid content pipeline.", nameof(profile));
    }

    internal int Count => _steps.Length;

    internal ScanRejectionReason? Process(ref string value, int min, int max)
    {
        try
        {
            foreach (var step in _steps)
            {
                var transformed = step.Transform(value);
                if (transformed is null) return ScanRejectionReason.TransformationFailed;
                if (transformed.Length > max) return ScanRejectionReason.TooLong;
                value = transformed;
            }
        }
        catch (Exception) { return ScanRejectionReason.TransformationFailed; }
        if (value.Length < min) return ScanRejectionReason.TooShort;
        if (_format != BarcodeValidation.None && !Matches(value)) return ScanRejectionReason.InvalidFormat;
        try
        {
            foreach (var check in _checks)
                if (!check(value)) return ScanRejectionReason.ValidationFailed;
        }
        catch (Exception) { return ScanRejectionReason.ValidationFailed; }
        return null;
    }

    private bool Matches(ReadOnlySpan<char> value)
    {
        var correctLength = _format switch
        {
            BarcodeValidation.Gtin => value.Length is 8 or 12 or 13 or 14,
            BarcodeValidation.Ean8 => value.Length == 8,
            BarcodeValidation.UpcA => value.Length == 12,
            BarcodeValidation.Ean13 => value.Length == 13,
            BarcodeValidation.Gtin14 => value.Length == 14,
            _ => false
        };
        if (!correctLength) return false;
        int sum = 0, weight = 1;
        for (int i = value.Length - 1; i >= 0; i--)
        {
            if (!char.IsAsciiDigit(value[i])) return false;
            sum += (value[i] - '0') * weight;
            weight = 4 - weight;
        }
        return sum % 10 == 0;
    }
}
