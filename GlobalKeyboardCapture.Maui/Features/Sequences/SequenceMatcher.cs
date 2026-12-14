using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal static class SequenceMatcher
{
    internal static bool Advance(SequenceRegistration registration, KeyGesture gesture, long timestamp, TimeProvider clock)
    {
        if (registration.Progress > 0
            && clock.GetElapsedTime(registration.LastTimestamp, timestamp) >= registration.Timeout)
        {
            registration.Progress = 0;
        }

        while (registration.Progress > 0 && registration.Sequence[registration.Progress] != gesture)
            registration.Progress = registration.Failure[registration.Progress - 1];
        if (registration.Sequence[registration.Progress] != gesture)
            return false;

        registration.Progress++;
        registration.LastTimestamp = timestamp;
        return registration.Progress == registration.Sequence.Length;
    }
}
