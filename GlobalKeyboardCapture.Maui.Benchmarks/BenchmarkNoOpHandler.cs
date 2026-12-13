using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Benchmarks;

internal sealed class BenchmarkNoOpHandler : IKeyHandler
{
    public bool ShouldHandle(KeyEventArgs key) => true;
    public void HandleKey(KeyEventArgs key) { }
}
