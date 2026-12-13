using System.Runtime.InteropServices;

namespace GlobalKeyboardCapture.Maui;

internal static partial class WindowsKeyboardText
{
    // Windows 10 1607+ flag 4 observes translation without changing the native dead-key buffer.
    public static unsafe string? Translate(uint virtualKey, uint scanCode)
    {
        byte* state = stackalloc byte[256];
        if (!GetKeyboardState(state)) return null;
        char* text = stackalloc char[16];
        var length = ToUnicodeEx(virtualKey, scanCode, state, text, 16, 4, GetKeyboardLayout(0));
        return length > 0 ? new string(text, 0, Math.Min(length, 16)) : string.Empty;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool GetKeyboardState(byte* state);

    [LibraryImport("user32.dll")]
    private static partial nint GetKeyboardLayout(uint threadId);

    [LibraryImport("user32.dll")]
    private static unsafe partial int ToUnicodeEx(uint virtualKey, uint scanCode, byte* state,
        char* buffer, int bufferSize, uint flags, nint layout);
}
