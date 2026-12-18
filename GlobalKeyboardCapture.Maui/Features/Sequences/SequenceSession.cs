using GlobalKeyboardCapture.Maui.Core.Models;
using GlobalKeyboardCapture.Maui.Core.Services;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class SequenceSession
{
    internal readonly Dictionary<string, SequenceRegistration> Entries = [];
    internal readonly SequenceOverlapResolver Overlap;
    internal KeyboardSourceId? Source;
    internal KeyboardInputOrigin Origin;
    internal CancellationToken Lifetime;

    internal SequenceSession() => Overlap = new(Entries);

    internal void Copy(SequenceRegistration item) =>
        Entries[item.Key] = new(item.Id, item.Key, item.Sequence, item.Action, item.Timeout) { Session = this };
}
