# GlobalKeyboardCapture.Generators

Install this optional analyzer alongside GlobalKeyboardCapture.Maui 2.1 or later. Use a top-level partial class with non-generic instance methods. The generator accepts synchronous void methods and Task methods taking one CancellationToken. Async void, invalid gestures and duplicate aliases produce GKC001, GKC002 and GKC003 respectively.

```csharp
using GlobalKeyboardCapture.Maui.Generated;

public partial class CheckoutViewModel
{
    public int Requests { get; private set; }

    [KeyboardShortcut("F2")]
    private void RequestLookup() => Requests++;
}
```

Keep the disposable returned by viewModel.RegisterKeyboardShortcuts(handler) for the lifetime of the active scope. Register the handler with the scope and dispose both when leaving the page. Use a dedicated handler to avoid replacing existing mappings.
