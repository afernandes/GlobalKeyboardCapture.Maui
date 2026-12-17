namespace GlobalKeyboardCapture.GS1;

/// <summary>Reason an element string could not be interpreted by the retail profile.</summary>
public enum Gs1Error
{
    /// <summary>All elements are valid.</summary>
    None,
    /// <summary>No elements were supplied.</summary>
    Empty,
    /// <summary>Unknown AIM identifier.</summary>
    UnsupportedSymbology,
    /// <summary>Expected an application identifier supported by this profile.</summary>
    UnsupportedIdentifier,
    /// <summary>The same application identifier occurred twice.</summary>
    DuplicateIdentifier,
    /// <summary>Incorrect length or separator placement.</summary>
    InvalidLength,
    /// <summary>Characters are outside the field's allowed character set.</summary>
    InvalidCharacter,
    /// <summary>GTIN verification failed.</summary>
    InvalidCheckDigit,
    /// <summary>Invalid expiration month or day.</summary>
    InvalidExpiration,
    /// <summary>The retail profile requires AI 01.</summary>
    MissingGtin
}
