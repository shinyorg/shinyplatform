using System.Diagnostics;

namespace Shiny.Obd.MauiDevFlow;

/// <summary>
/// Wraps the app's <see cref="IObdTransport"/> and records each command and reply. Everything is passed
/// through unchanged, including failures.
/// </summary>
sealed class DevFlowObdTransport(IObdTransport inner, ObdDevFlowRecorder recorder) : IObdTransport, IDisposable
{
    internal IObdTransport Inner => inner;

    public bool IsConnected => inner.IsConnected;

    public async Task Connect(CancellationToken ct = default)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await inner.Connect(ct).ConfigureAwait(false);
            recorder.Lifecycle("connect", Stopwatch.GetElapsedTime(started), null);
        }
        catch (Exception ex)
        {
            recorder.Lifecycle("connect", Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
    }

    public async Task Disconnect()
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await inner.Disconnect().ConfigureAwait(false);
            recorder.Lifecycle("disconnect", Stopwatch.GetElapsedTime(started), null);
        }
        catch (Exception ex)
        {
            recorder.Lifecycle("disconnect", Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
    }

    public async Task<string> Send(string command, CancellationToken ct = default)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var response = await inner.Send(command, ct).ConfigureAwait(false);
            recorder.Sent(command, response, Stopwatch.GetElapsedTime(started), null);
            return response;
        }
        catch (Exception ex)
        {
            recorder.Sent(command, null, Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
    }

    public ValueTask DisposeAsync() => inner.DisposeAsync();

    // ObdConnection explains why a transport needs synchronous disposal too: a container tearing down a
    // singleton synchronously throws for a type that only implements IAsyncDisposable.
    public void Dispose()
    {
        if (inner is IDisposable sync)
        {
            sync.Dispose();
            return;
        }
        var pending = inner.DisposeAsync();
        if (pending.IsCompleted)
            pending.GetAwaiter().GetResult();
        else
            pending.AsTask().GetAwaiter().GetResult();
    }
}
