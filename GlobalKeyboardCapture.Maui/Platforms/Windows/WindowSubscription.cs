using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;
using GlobalKeyboardCapture.Maui.Core.Execution;
using KeyEventArgs = GlobalKeyboardCapture.Maui.Core.Models.KeyEventArgs;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml;
using Windows.System;
using Windows.UI.Core;

namespace GlobalKeyboardCapture.Maui;

internal sealed class WindowSubscription(Microsoft.UI.Xaml.Window window)
{
    public long Id { get; } = KeyboardWindowIdentity.Get(window);
    public Microsoft.UI.Xaml.Window Window { get; } = window;
    public Microsoft.UI.Xaml.UIElement? SubscribedContent { get; set; }
    public FrameworkElement? UnloadedContent { get; set; }
    public DispatcherQueueTimer? ContentRetryTimer { get; set; }
}
