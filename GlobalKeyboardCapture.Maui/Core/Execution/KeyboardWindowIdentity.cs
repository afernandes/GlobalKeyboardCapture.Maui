using System.Runtime.CompilerServices;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

internal sealed class KeyboardWindowIdentity
{
    private static readonly ConditionalWeakTable<object, KeyboardWindowIdentity> Identities = new();
    private static long _next;
    private readonly long _id = Interlocked.Increment(ref _next);

    internal static long Get(object window) =>
        Identities.GetValue(window, static _ => new KeyboardWindowIdentity())._id;
}
