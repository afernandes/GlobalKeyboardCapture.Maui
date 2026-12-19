namespace GlobalKeyboardCapture.Maui.Configuration;

/// <summary>Lifetime of the optional repeat history in a barcode reader.</summary>
public enum DuplicateHistoryLifetime
{
    /// <summary>Keep history within one read operation or stream.</summary>
    Session,
    /// <summary>Retain history across operations on this reader until cleared or expired.</summary>
    Reader
}
