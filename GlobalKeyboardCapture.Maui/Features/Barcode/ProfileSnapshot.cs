using System.Collections.Frozen;
using GlobalKeyboardCapture.Maui.Configuration;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed record ProfileSnapshot(
    string Name,
    TimeSpan InterCharacterTimeout,
    int MinLength,
    int MaxLength,
    FrozenSet<KeyboardKey> TerminatorKeys,
    FrozenSet<char> TerminatorCharacters,
    string? Prefix,
    string? Suffix,
    bool RequirePrefix,
    bool RequireSuffix,
    bool StripPrefix,
    bool StripSuffix,
    bool TrimWhitespace,
    TimeSpan? MaxAverageInterCharacterDelay,
    int? DeviceId,
    char? StartCharacter = null,
    string? EndDelimiter = null,
    int? FixedLength = null,
    string? DeviceDescriptor = null, ScannerMatchPolicy Policy = ScannerMatchPolicy.FirstValid)
{
    internal BarcodeContentPipeline? Content { get; init; }
    internal DuplicateScanPolicy Duplicates { get; init; }
    internal DuplicateHistoryLifetime HistoryLifetime { get; init; }
    internal InvalidExtensionPolicy InvalidExtension { get; init; }
    internal TimeSpan RepeatWindow { get; init; }
    private readonly int[] _failure = BuildFailure(EndDelimiter);
    internal ReadOnlySpan<int> Failure => _failure;

    private static int[] BuildFailure(string? delimiter)
    {
        if (delimiter is null) return [];
        var table = new int[delimiter.Length];
        for (int i = 1, matched = 0; i < delimiter.Length; i++)
        {
            while (matched > 0 && delimiter[i] != delimiter[matched]) matched = table[matched - 1];
            if (delimiter[i] == delimiter[matched]) matched++;
            table[i] = matched;
        }
        return table;
    }

    public static ProfileSnapshot Create(BarcodeScannerProfile profile)
    {
        if (profile.InterCharacterTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(profile));
        if (profile.MinLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(profile));
        if (profile.MaxLength < profile.MinLength)
            throw new ArgumentOutOfRangeException(nameof(profile));
        if (profile.EndDelimiter is { Length: 0 } || profile.FixedLength < profile.MinLength
            || profile.FixedLength > profile.MaxLength || (profile.FixedLength.HasValue && profile.EndDelimiter is not null))
            throw new ArgumentException("Invalid or conflicting frame boundaries.", nameof(profile));
        if (profile.TerminatorKeys.Count == 0 && profile.TerminatorCharacters.Count == 0
            && profile.EndDelimiter is null && profile.FixedLength is null)
            throw new ArgumentException("A barcode scanner profile requires at least one terminator.", nameof(profile));
        if (profile.RequirePrefix && string.IsNullOrEmpty(profile.Prefix))
            throw new ArgumentException("A required barcode prefix cannot be empty.", nameof(profile));
        if (profile.RequireSuffix && string.IsNullOrEmpty(profile.Suffix))
            throw new ArgumentException("A required barcode suffix cannot be empty.", nameof(profile));
        if (profile.MaxAverageInterCharacterDelay <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(profile));

        return new ProfileSnapshot(
            profile.Name,
            profile.InterCharacterTimeout,
            profile.MinLength,
            profile.MaxLength,
            profile.TerminatorKeys.ToFrozenSet(),
            profile.TerminatorCharacters.ToFrozenSet(),
            profile.Prefix,
            profile.Suffix,
            profile.RequirePrefix,
            profile.RequireSuffix,
            profile.StripPrefix,
            profile.StripSuffix,
            profile.TrimWhitespace,
            profile.MaxAverageInterCharacterDelay,
            profile.DeviceId,
            profile.StartCharacter,
            profile.EndDelimiter,
            profile.FixedLength,
            profile.DeviceDescriptor)
        { Content = new BarcodeContentPipeline(profile) };
    }

    internal static ProfileSnapshot[] Compile(KeyHandlerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!Enum.IsDefined(options.ScannerMatchPolicy)) throw new ArgumentOutOfRangeException(nameof(options.ScannerMatchPolicy));
        if (!Enum.IsDefined(options.DuplicateHistoryLifetime) || !Enum.IsDefined(options.InvalidExtensionPolicy))
            throw new ArgumentOutOfRangeException(nameof(options));
        if (!Enum.IsDefined(options.DuplicateScanPolicy) || options.DuplicateScanWindow <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options));
        if (options.BarcodeProfiles.Count == 0)
        {
            ValidateLegacyOptions(options);
            return
            [
                new ProfileSnapshot(
                    "Default",
                    TimeSpan.FromMilliseconds(options.BarcodeTimeout),
                    options.MinBarcodeLength,
                    options.MaxBarcodeLength,
                    new[] { KeyboardKey.Enter }.ToFrozenSet(),
                    FrozenSet<char>.Empty,
                    null,
                    null,
                    false,
                    false,
                    true,
                    true,
                    true,
                    null,
                    null) { HistoryLifetime = options.DuplicateHistoryLifetime,
                InvalidExtension = options.InvalidExtensionPolicy,
                Duplicates = options.DuplicateScanPolicy, RepeatWindow = options.DuplicateScanWindow }
            ];
        }

        var profiles = new ProfileSnapshot[options.BarcodeProfiles.Count];
        for (var i = 0; i < options.BarcodeProfiles.Count; i++)
        {
            var profile = options.BarcodeProfiles[i]
                ?? throw new ArgumentException("Barcode profiles cannot contain null entries.", nameof(options));
            profiles[i] = Create(profile) with
            {
                Policy = options.ScannerMatchPolicy,
                HistoryLifetime = options.DuplicateHistoryLifetime,
                InvalidExtension = options.InvalidExtensionPolicy,
                Duplicates = options.DuplicateScanPolicy,
                RepeatWindow = options.DuplicateScanWindow
            };
        }
        if (options.DuplicateScanPolicy != DuplicateScanPolicy.Allow &&
            profiles.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() != profiles.Length)
            throw new ArgumentException("Repeat detection requires unique profile names.", nameof(options));
        if (options.ScannerMatchPolicy == ScannerMatchPolicy.HighestPriority)
            return profiles.Select((profile, i) => (profile, Priority: options.BarcodeProfiles[i].Priority))
                .OrderByDescending(pair => pair.Priority).Select(pair => pair.profile).ToArray();
        return profiles;
    }

    private static void ValidateLegacyOptions(KeyHandlerOptions options)
    {
        if (options.BarcodeTimeout <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "Barcode timeout must be greater than zero.");
        if (options.MinBarcodeLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "Minimum barcode length must be greater than zero.");
        if (options.MaxBarcodeLength < options.MinBarcodeLength)
            throw new ArgumentOutOfRangeException(nameof(options), "Maximum barcode length must be greater than or equal to the minimum length.");
    }
}
