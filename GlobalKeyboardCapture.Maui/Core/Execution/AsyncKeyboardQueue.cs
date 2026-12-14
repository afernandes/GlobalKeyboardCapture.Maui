using System.Threading.Channels;
using GlobalKeyboardCapture.Maui.Core.Models;

namespace GlobalKeyboardCapture.Maui.Core.Execution;

internal sealed class AsyncKeyboardQueue
{
    private readonly Channel<KeyEventArgs> _channel;
    private readonly Func<KeyEventArgs, CancellationToken, Task> _execute;
    private readonly Action<Exception> _reportError;
    private readonly object _gate = new();
    private CancellationTokenSource? _current;
    private bool _disposed;

    public AsyncKeyboardQueue(int capacity, Func<KeyEventArgs, CancellationToken, Task> execute,
        Action<Exception> reportError)
    {
        _execute = execute;
        _reportError = reportError;
        _channel = Channel.CreateBounded<KeyEventArgs>(new BoundedChannelOptions(capacity)
        {
            SingleReader = false,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait,
            AllowSynchronousContinuations = false
        });
        Completion = Task.Run(RunAsync);
    }

    public Task Completion { get; }
    public bool TryEnqueue(KeyEventArgs key)
    {
        var snapshot = key.CreateSnapshot();
        snapshot.InputLifetime = key.InputLifetime;
        return _channel.Writer.TryWrite(snapshot);
    }

    public void Reset()
    {
        CancellationTokenSource? current;
        lock (_gate)
        {
            while (_channel.Reader.TryRead(out _)) { }
            current = _current;
        }
        try { current?.Cancel(); }
        catch (ObjectDisposedException) { }
        catch (Exception exception) { _reportError(exception); }
    }

    private async Task RunAsync()
    {
        while (await _channel.Reader.WaitToReadAsync().ConfigureAwait(false))
        {
            KeyEventArgs? key;
            CancellationTokenSource cancellation;
            lock (_gate)
            {
                if (_disposed || !_channel.Reader.TryRead(out key)) continue;
                if (key.InputLifetime.IsCancellationRequested) continue;
                _current = cancellation = key.InputLifetime.CanBeCanceled
                    ? CancellationTokenSource.CreateLinkedTokenSource(key.InputLifetime)
                    : new CancellationTokenSource();
            }
            try { await _execute(key, cancellation.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            catch (Exception exception) { _reportError(exception); }
            finally
            {
                lock (_gate) _current = null;
                cancellation.Dispose();
            }
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _channel.Writer.TryComplete();
            while (_channel.Reader.TryRead(out _)) { }
        }
        Reset();
    }
}
