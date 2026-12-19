using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class SequenceDefinition(
    long id,
    string key,
    KeyGesture[] sequence,
    Action action,
    TimeSpan timeout)
{
    public long Id { get; } = id;
    public string Key { get; } = key;
    public KeyGesture[] Sequence { get; } = sequence;
    public int[] Failure { get; } = BuildFailure(sequence);
    public Action Action { get; } = action;
    public TimeSpan Timeout { get; } = timeout;

    private static int[] BuildFailure(KeyGesture[] gestures)
    {
        var result = new int[gestures.Length];
        for (int i = 1, length = 0; i < gestures.Length; i++)
        {
            while (length > 0 && gestures[i] != gestures[length]) length = result[length - 1];
            if (gestures[i] == gestures[length]) length++;
            result[i] = length;
        }
        return result;
    }
}
