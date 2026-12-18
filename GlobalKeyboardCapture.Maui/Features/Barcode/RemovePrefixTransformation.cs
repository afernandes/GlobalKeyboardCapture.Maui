namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Remove one literal prefix if present using ordinal comparison.</summary>
public sealed class RemovePrefixTransformation : IBarcodeTransformation
{
    private readonly string _prefix;

    /// <summary>Creates a case-sensitive prefix transformation.</summary>
    public RemovePrefixTransformation(string prefix)
    {
        ArgumentException.ThrowIfNullOrEmpty(prefix);
        _prefix = prefix;
    }

    /// <inheritdoc/>
    public string Transform(string value) =>
        value.StartsWith(_prefix, StringComparison.Ordinal) ? value[_prefix.Length..] : value;
}
