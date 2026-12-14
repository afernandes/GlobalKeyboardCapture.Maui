using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class SequenceOverlapResolver(Dictionary<string, SequenceRegistration> sequences)
{
    internal void ThrowIfAmbiguous(string replacementKey, KeyGesture[] sequence)
    {
        foreach (var registration in sequences.Values)
        {
            if (registration.Key == replacementKey)
                continue;
            if (IsStrictPrefix(sequence, registration.Sequence)
                || IsStrictPrefix(registration.Sequence, sequence))
            {
                throw new InvalidOperationException(
                    $"The sequence '{string.Join(", ", sequence)}' overlaps " +
                    $"with '{string.Join(", ", registration.Sequence)}'.");
            }
        }
    }

    internal bool HasActiveLongerCandidate(SequenceRegistration shorter)
    {
        foreach (var candidate in sequences.Values)
        {
            if (ReferenceEquals(candidate, shorter)
                || candidate.Progress < shorter.Sequence.Length
                || !IsStrictPrefix(shorter.Sequence, candidate.Sequence))
            {
                continue;
            }
            return true;
        }
        return false;
    }

    internal static bool IsStrictPrefix(
        IReadOnlyList<KeyGesture> prefix,
        IReadOnlyList<KeyGesture> sequence)
    {
        if (prefix.Count >= sequence.Count)
            return false;
        for (var index = 0; index < prefix.Count; index++)
        {
            if (prefix[index] != sequence[index])
                return false;
        }
        return true;
    }
}
