namespace GlobalKeyboardCapture.GS1;

/// <summary>Immutable result. Invalid input never exposes partially decoded business data.</summary>
public sealed class Gs1Result
{
    internal Gs1Result(string raw, string? aim, Gs1Error error, int offset,
        string? gtin = null, string? batch = null, string? serial = null, DateOnly? expiry = null)
    {
        RawValue = raw;
        SymbologyIdentifier = aim;
        Error = error;
        ErrorOffset = offset;
        Gtin = gtin;
        BatchNumber = batch;
        SerialNumber = serial;
        ExpirationDate = expiry;
    }

    /// <summary>Original unmodified input, including separators.</summary>
    public string RawValue { get; }
    /// <summary>Optional AIM prefix.</summary>
    public string? SymbologyIdentifier { get; }
    /// <summary>Whether this is a valid retail element string.</summary>
    public bool IsValid => Error == Gs1Error.None;
    /// <summary>Failure reason, or None.</summary>
    public Gs1Error Error { get; }
    /// <summary>Zero-based offset of the invalid element or character, or -1 on success.</summary>
    public int ErrorOffset { get; }
    /// <summary>GTIN including leading zeros and its check digit.</summary>
    public string? Gtin { get; }
    /// <summary>AI 10 batch or lot.</summary>
    public string? BatchNumber { get; }
    /// <summary>AI 21 serial number.</summary>
    public string? SerialNumber { get; }
    /// <summary>AI 17 date. Day zero denotes the last day of the month.</summary>
    public DateOnly? ExpirationDate { get; }
}
