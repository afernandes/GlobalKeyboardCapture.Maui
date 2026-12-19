using System.Runtime.CompilerServices;
using GlobalKeyboardCapture.Maui.Core.Execution;
using GlobalKeyboardCapture.Maui.Core.Interfaces;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Handlers;

/// <summary>
/// Dispatches normalized key gestures to actions on the MAUI main thread.
/// </summary>
public sealed class HotkeyHandler : IKeyHandler, IContextualResettableKeyHandler, IKeyBindingProvider
{
    /// <summary>Gets or initializes the UI scheduler and callback error reporter.</summary>
    public KeyboardActionDispatcher Execution { get; init; } = new();
    private long _inputGeneration;
    private readonly HashSet<HotkeyInvocation> _scheduled = [];

    void IContextualResettableKeyHandler.ResetInput(KeyboardInputContext context)
    {
        lock (_hotkeysLock)
        {
            _scheduled.RemoveWhere(invocation => invocation.Matches(context));
            foreach (var item in _hotkeys.Values) item.Async?.Reset(context);
        }
    }

    /// <inheritdoc/>
    public void ResetInput()
    {
        lock (_hotkeysLock)
        {
            Interlocked.Increment(ref _inputGeneration);
            _scheduled.Clear();
            foreach (var item in _hotkeys.Values) item.Async?.Reset();
        }
    }

    /// <summary>Registers an MVVM command. Disabled commands pass through unless explicitly consumed.</summary>
    public IDisposable RegisterCommand(string gesture, System.Windows.Input.ICommand command,
        object? parameter = null, bool consumeWhenDisabled = false)
    {
        ArgumentNullException.ThrowIfNull(command);
        return RegisterCore(ParseGesture(gesture, nameof(gesture)), () =>
        {
            if (command.CanExecute(parameter)) command.Execute(parameter);
        }, consumeWhenDisabled ? null : () => command.CanExecute(parameter), null);
    }

    /// <summary>Schedules async work on the configured dispatcher. Dispose the token to cancel pending work.</summary>
    public IDisposable RegisterHotkeyAsync(string gesture, Func<CancellationToken, Task> action,
        KeyboardConcurrencyPolicy policy = KeyboardConcurrencyPolicy.IgnoreWhileRunning, int capacity = 32)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (!Enum.IsDefined(policy)) throw new ArgumentOutOfRangeException(nameof(policy));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        var asyncAction = new AsyncHotkey(action, policy, capacity, Execution);
        return RegisterCore(ParseGesture(gesture, nameof(gesture)), null, null, asyncAction);
    }

    private const int INITIAL_HOTKEY_CAPACITY = 16;

    private readonly Dictionary<KeyGesture, HotkeyRegistration> _hotkeys = new(INITIAL_HOTKEY_CAPACITY);
    private readonly Dictionary<KeyBinding, HotkeyRegistration> _locatedHotkeys = [];
    private readonly object _hotkeysLock = new();
    private long _nextRegistrationId;
    private long _bindingVersion;
    private string? _shortcutId;
    internal string? ShortcutId
    {
        get => _shortcutId;
        set
        {
            if (_shortcutId == value) return;
            _shortcutId = value;
            Interlocked.Increment(ref _bindingVersion);
        }
    }
    internal long BindingVersion => Interlocked.Read(ref _bindingVersion);

    /// <summary>
    /// Gets the number of currently registered hotkeys.
    /// </summary>
    public int HotkeyCount
    {
        get
        {
            lock (_hotkeysLock)
            {
                return _hotkeys.Count + _locatedHotkeys.Count;
            }
        }
    }

    /// <summary>
    /// Gets a snapshot of currently registered gestures.
    /// </summary>
    public IReadOnlyCollection<KeyGesture> RegisteredHotkeys
    {
        get
        {
            lock (_hotkeysLock)
            {
                return _hotkeys.Keys.Concat(_locatedHotkeys.Keys.Select(key => key.Gesture)).Distinct().ToArray();
            }
        }
    }

    /// <summary>Gets a detached snapshot including location-specific bindings.</summary>
    public IReadOnlyList<KeyBinding> RegisteredBindings
    {
        get
        {
            lock (_hotkeysLock)
                return _hotkeys.Keys.Select(key => new KeyBinding(key)).Concat(_locatedHotkeys.Keys).ToArray();
        }
    }

    /// <summary>Reports bindings that can match the same gesture and physical location.</summary>
    public IReadOnlyList<KeyBinding> GetConflicts(KeyBinding binding) =>
        RegisteredBindings.Where(existing => existing.Overlaps(binding)).ToArray();

    /// <summary>Registers a location-aware binding. Specific locations take precedence over location-independent bindings.</summary>
    public IDisposable RegisterHotkey(KeyBinding binding, Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (binding.Gesture.Key == KeyboardKey.None) throw new ArgumentException("Empty binding.", nameof(binding));
        if (binding.Location is null) return RegisterHotkey(binding.Gesture, action);
        lock (_hotkeysLock)
        {
            var registration = new HotkeyRegistration(++_nextRegistrationId, action);
            _locatedHotkeys[binding] = registration;
            Interlocked.Increment(ref _bindingVersion);
            return new KeyboardRegistrationToken(() =>
            {
                lock (_hotkeysLock)
                    if (_locatedHotkeys.TryGetValue(binding, out var current) && current.Id == registration.Id)
                    {
                        _locatedHotkeys.Remove(binding);
                        Interlocked.Increment(ref _bindingVersion);
                    }
            });
        }
    }

    /// <summary>Registers only when no overlapping binding exists; leaves existing registrations unchanged on conflict.</summary>
    public bool TryRegisterHotkey(KeyBinding binding, Action action, out IDisposable? registration)
    {
        ArgumentNullException.ThrowIfNull(action);
        lock (_hotkeysLock)
        {
            registration = null;
            if (GetConflicts(binding).Count > 0) return false;
            registration = RegisterHotkey(binding, action);
            return true;
        }
    }

    /// <summary>Removes an exact location-aware binding.</summary>
    public bool UnregisterHotkey(KeyBinding binding)
    {
        lock (_hotkeysLock)
        {
            if (!binding.Location.HasValue) return UnregisterHotkey(binding.Gesture);
            if (!_locatedHotkeys.Remove(binding)) return false;
            Interlocked.Increment(ref _bindingVersion);
            return true;
        }
    }

    /// <summary>
    /// Registers a key and legacy modifier flags.
    /// </summary>
    public IDisposable RegisterHotkey(
        string key,
        bool requireControl,
        bool requireAlt,
        bool requireShift,
        Action action)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(action);

        var gesture = ParseGesture(key, nameof(key));
        var modifiers = gesture.Modifiers;
        if (requireControl) modifiers |= KeyModifiers.Control;
        if (requireAlt) modifiers |= KeyModifiers.Alt;
        if (requireShift) modifiers |= KeyModifiers.Shift;

        gesture = gesture.Key == KeyboardKey.Character
            ? new KeyGesture(gesture.Character!.Value, modifiers)
            : new KeyGesture(gesture.Key, modifiers);
        return RegisterHotkey(gesture, action);
    }

    /// <summary>
    /// Registers a gesture represented by an existing keyboard event.
    /// </summary>
    public IDisposable RegisterHotkey(KeyEventArgs hotKey, Action action)
    {
        ArgumentNullException.ThrowIfNull(hotKey);
        return RegisterHotkey(KeyGesture.FromEvent(hotKey), action);
    }

    /// <summary>
    /// Registers a textual gesture. Modifier order and supported aliases are normalized.
    /// </summary>
    public IDisposable RegisterHotkey(string hotKey, Action action)
    {
        ArgumentException.ThrowIfNullOrEmpty(hotKey);
        return RegisterHotkey(ParseGesture(hotKey, nameof(hotKey)), action);
    }

    /// <summary>
    /// Registers a typed gesture and returns an idempotent token that removes exactly
    /// that registration when disposed.
    /// </summary>
    public IDisposable RegisterHotkey(KeyGesture hotKey, Action action) =>
        RegisterCore(hotKey, action, null, null);

    private IDisposable RegisterCore(KeyGesture hotKey, Action? action, Func<bool>? enabled, AsyncHotkey? asyncAction)
    {
        if (asyncAction is null) ArgumentNullException.ThrowIfNull(action);
        if (hotKey.Key == KeyboardKey.None)
            throw new ArgumentException("A hotkey must contain a logical key.", nameof(hotKey));

        lock (_hotkeysLock)
        {
            if (_hotkeys.TryGetValue(hotKey, out var previous)) previous.Async?.Reset();
            var registration = new HotkeyRegistration(++_nextRegistrationId, action, enabled, asyncAction);
            _hotkeys[hotKey] = registration;
            Interlocked.Increment(ref _bindingVersion);
            return new HotkeyRegistrationToken(this, hotKey, registration.Id);
        }
    }

    /// <summary>
    /// Removes a textual hotkey registration.
    /// </summary>
    public bool UnregisterHotkey(string hotKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(hotKey);
        return UnregisterHotkey(ParseGesture(hotKey, nameof(hotKey)));
    }

    /// <summary>
    /// Removes a hotkey represented by a keyboard event.
    /// </summary>
    public bool UnregisterHotkey(KeyEventArgs hotKey)
    {
        ArgumentNullException.ThrowIfNull(hotKey);
        return UnregisterHotkey(KeyGesture.FromEvent(hotKey));
    }

    /// <summary>
    /// Removes a typed hotkey.
    /// </summary>
    public bool UnregisterHotkey(KeyGesture hotKey)
    {
        lock (_hotkeysLock)
        {
            if (!_hotkeys.Remove(hotKey, out var removed)) return false;
            Interlocked.Increment(ref _bindingVersion);
            removed.Async?.Reset();
            return true;
        }
    }

    /// <summary>
    /// Removes every registered hotkey.
    /// </summary>
    public void ClearHotkeys()
    {
        lock (_hotkeysLock)
        {
            ResetInput();
            _hotkeys.Clear();
            Interlocked.Increment(ref _bindingVersion);
            _locatedHotkeys.Clear();
        }
    }

    /// <inheritdoc />
    public void HandleKey(KeyEventArgs key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!KeyGesture.TryFromEvent(key, out var gesture))
            return;

        Func<bool>? enabled = null;
        Action? action = null;
        HotkeyInvocation? invocation = null;
        long registrationId = 0;
        var generation = Interlocked.Read(ref _inputGeneration);
        var binding = new KeyBinding(gesture, key.Location);
        lock (_hotkeysLock)
        {
            if (_locatedHotkeys.TryGetValue(binding, out var registration) || _hotkeys.TryGetValue(gesture, out registration))
            {
                invocation = new HotkeyInvocation(key);
                _scheduled.Add(invocation);
                if (registration.Async is { } asyncAction)
                {
                    action = () => asyncAction.Invoke(invocation);
                }
                else
                    action = registration.Action;
                enabled = registration.Enabled;
                registrationId = registration.Id;
            }
        }

        if (invocation is null) return;
        if (enabled is not null)
        {
            var allowed = false;
            try { allowed = enabled(); }
            finally
            {
                if (!allowed)
                {
                    lock (_hotkeysLock) _scheduled.Remove(invocation);
                }
            }
            if (!allowed) return;
            lock (_hotkeysLock)
                if (!_scheduled.Contains(invocation)) return;
        }

        if (Schedule(action!, binding, gesture, registrationId, generation, invocation)) key.Handled = true;
    }

    private bool Schedule(Action action, KeyBinding binding, KeyGesture gesture, long registrationId, long generation, HotkeyInvocation invocation)
    {
        return Execution.Dispatch(action, "HotkeyAction", () =>
        {
            lock (_hotkeysLock)
                return _scheduled.Remove(invocation) && !invocation.Lifetime.IsCancellationRequested && generation == _inputGeneration &&
                    (_locatedHotkeys.TryGetValue(binding, out var current) || _hotkeys.TryGetValue(gesture, out current))
                    && current.Id == registrationId;
        }, () =>
        {
            lock (_hotkeysLock) _scheduled.Remove(invocation);
        });
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ShouldHandle(KeyEventArgs key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Core.Services.KeyboardEventEligibility.Hotkey(key);
    }

    private static KeyGesture ParseGesture(string value, string parameterName)
    {
        try
        {
            return KeyGesture.Parse(value);
        }
        catch (FormatException exception)
        {
            throw new ArgumentException(exception.Message, parameterName, exception);
        }
    }

    internal void UnregisterHotkey(KeyGesture gesture, long registrationId)
    {
        lock (_hotkeysLock)
        {
            if (_hotkeys.TryGetValue(gesture, out var current) && current.Id == registrationId)
                UnregisterHotkey(gesture);
        }
    }
}
