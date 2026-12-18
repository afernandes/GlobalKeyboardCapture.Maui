using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal static class BarcodeValidator
{
    internal static void Reject(bool observed, ref List<ScanRejection>? rejected, string? profile, ScanRejectionReason reason, long window)
    {
        if (observed)
            (rejected ??= []).Add(new ScanRejection(profile, reason, window));
    }

    internal static BarcodeScanResult? TryCompleteScan(TimeProvider clock, bool observed, ScannerState state, KeyEventArgs terminator,
        bool logical, char? character, ref List<ScanRejection>? rejected)
    {
        if (state.IsOverflowed)
        {
            Reject(observed, ref rejected, state.Profile.Name, ScanRejectionReason.TooLong, terminator.WindowId);
            return null;
        }

        var profile = state.Profile;
        var rawValue = state.Buffer.ToString();
        var value = profile.TrimWhitespace ? rawValue.Trim() : rawValue;

        var hasPrefix = profile.Prefix is not null
            && value.StartsWith(profile.Prefix, StringComparison.Ordinal);
        if (profile.RequirePrefix && !hasPrefix)
        {
            Reject(observed, ref rejected, profile.Name, ScanRejectionReason.MissingPrefix, terminator.WindowId);
            return null;
        }

        var prefixRemoved = hasPrefix && profile.StripPrefix;
        if (prefixRemoved)
            value = value[profile.Prefix!.Length..];

        var hasSuffix = profile.Suffix is not null
            && value.EndsWith(profile.Suffix, StringComparison.Ordinal);
        if (profile.RequireSuffix && !hasSuffix)
        {
            Reject(observed, ref rejected, profile.Name, ScanRejectionReason.MissingSuffix, terminator.WindowId);
            return null;
        }

        var suffixRemoved = hasSuffix && profile.StripSuffix;
        if (suffixRemoved)
            value = value[..^profile.Suffix!.Length];

        if (profile.TrimWhitespace)
            value = value.Trim();

        if (profile.Content?.Process(ref value, profile.MinLength, profile.MaxLength) is { } failure)
        {
            Reject(observed, ref rejected, profile.Name, failure, terminator.WindowId);
            return null;
        }

        if (value.Length < profile.MinLength)
        {
            Reject(observed, ref rejected, profile.Name, ScanRejectionReason.TooShort, terminator.WindowId);
            return null;
        }

        var duration = state.GetDuration(clock);
        if (profile.MaxAverageInterCharacterDelay.HasValue && state.Buffer.Length > 1)
        {
            var average = ScannerTimingPolicy.Average(duration, state.Buffer.Length);
            if (ScannerTimingPolicy.TooSlow(average, profile.MaxAverageInterCharacterDelay))
            {
                Reject(observed, ref rejected, profile.Name, ScanRejectionReason.TypingTooSlow, terminator.WindowId);
                return null;
            }
        }

        return new BarcodeScanResult
        {
            AppliedTransformations = profile.Content?.Count ?? 0,
            Value = value,
            RawValue = rawValue,
            ProfileName = profile.Name,
            Duration = duration,
            CharacterCount = state.Buffer.Length,
            Device = state.Device,
            WindowId = terminator.WindowId,
            TerminatorKey = logical ? terminator.Key : KeyboardKey.None,
            TerminatorCharacter = logical || state.FixedCompletion ? null : character,
            PrefixRemoved = prefixRemoved,
            SuffixRemoved = suffixRemoved
        };
    }
}
