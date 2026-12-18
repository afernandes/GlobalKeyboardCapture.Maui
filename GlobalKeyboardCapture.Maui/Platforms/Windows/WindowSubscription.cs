using GlobalKeyboardCapture.Maui.Core.Execution;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;
using KeyEventArgs = GlobalKeyboardCapture.Maui.Core.Models.KeyEventArgs;

namespace GlobalKeyboardCapture.Maui;

internal sealed class WindowSubscription(Microsoft.UI.Xaml.Window window)
{
    public long Id { get; } = KeyboardWindowIdentity.Get(window);
    public Microsoft.UI.Xaml.Window Window { get; } = window;
    public Microsoft.UI.Xaml.UIElement? SubscribedContent { get; set; }
    public FrameworkElement? UnloadedContent { get; set; }
    public DispatcherQueueTimer? ContentRetryTimer { get; set; }
}
