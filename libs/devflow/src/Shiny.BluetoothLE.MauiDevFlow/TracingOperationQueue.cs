using Shiny.BluetoothLE.Intrastructure;

namespace Shiny.BluetoothLE.MauiDevFlow;

/// <summary>
/// Decorates Shiny's <see cref="IOperationQueue"/>, which every platform peripheral uses to run its GATT
/// operations one at a time. Each operation is timed twice: how long it waited behind others, and how long
/// it ran once it had the queue. Peripherals are not touched, so their optional interfaces stay intact.
/// </summary>
/// <remarks>
/// The queue sees the Shiny method that queued the work (its <c>caller</c>), never the peripheral, the
/// characteristic or the value; those come from <see cref="MonitoredPeripheral"/>. Connections, scans,
/// notifications, MTU requests and pairing never go through the queue.
/// </remarks>
public sealed class TracingOperationQueue : IOperationQueue
{
    readonly BleDevFlowRecorder recorder;

    internal TracingOperationQueue(IOperationQueue inner, BleDevFlowRecorder recorder)
    {
        Inner = inner;
        this.recorder = recorder;
    }

    /// <summary>The app's operation queue.</summary>
    public IOperationQueue Inner { get; }

    /// <inheritdoc />
    public async Task Queue(Func<Task> task, CancellationToken cancellToken, string? caller)
    {
        var queuedAt = recorder.OperationQueued();
        long? startedAt = null;
        try
        {
            await Inner.Queue(
                () =>
                {
                    startedAt = recorder.OperationStarted();
                    return task();
                },
                cancellToken,
                caller).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            recorder.OperationFinished(caller, queuedAt, startedAt, ex);
            throw;
        }
        recorder.OperationFinished(caller, queuedAt, startedAt, null);
    }
}
