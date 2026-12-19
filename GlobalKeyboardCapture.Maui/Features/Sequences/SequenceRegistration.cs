using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

internal sealed class SequenceRegistration(SequenceDefinition definition)
{
    internal SequenceDefinition Definition { get; } = definition;
    internal SequenceSession? Session { get; init; }
    internal SequenceInvocation? Pending { get; set; }
    public long Id => Definition.Id;
    public string Key => Definition.Key;
    public KeyGesture[] Sequence => Definition.Sequence;
    public int[] Failure => Definition.Failure;
    public Action Action => Definition.Action;
    public TimeSpan Timeout => Definition.Timeout;
    public int Progress { get; set; }
    public long LastTimestamp { get; set; }
    public bool IsCompletionPending => Pending is not null;
    public ITimer? PendingTimer { get; set; }
    public ITimer? PartialTimer { get; set; }
    public long TimerGeneration { get; set; }
    public long PartialGeneration { get; set; }

}
