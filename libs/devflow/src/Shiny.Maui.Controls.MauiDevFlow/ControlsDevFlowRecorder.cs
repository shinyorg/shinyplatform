using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.Controls.Camera;
using Shiny.Maui.Controls.Images;
using Shiny.MauiDevFlow;

namespace Shiny.Maui.Controls.MauiDevFlow;

/// <summary>
/// Records scans, image loads and toasts, and holds the barcodes waiting to be returned by the app's next
/// scans. A singleton from app startup, so activity before the DevFlow agent starts is kept.
/// </summary>
public sealed class ControlsDevFlowRecorder
{
    readonly AsyncLocal<bool> pluginCall = new();
    readonly Lock gate = new();
    readonly List<BarcodeInjection> queued = [];
    readonly List<TaskCompletionSource<BarcodeInjection>> waiting = [];
    readonly Dictionary<ImageOrigin, int> imageHits = new();
    volatile bool simulating;
    int imageFailures;
    long networkBytes;

    internal ControlsDevFlowRecorder(ControlsDevFlowOptions options)
    {
        Options = options;
        simulating = options.SimulateScanner;
        Events = new DevFlowEventStream<ControlsEvent>(options.Capacity);
    }

    internal ControlsDevFlowOptions Options { get; }

    /// <summary>Scans, image loads and toasts, oldest first.</summary>
    public DevFlowEventStream<ControlsEvent> Events { get; }

    /// <summary>True while barcode scans are simulated: they wait for injected barcodes instead of opening the camera.</summary>
    internal bool SimulatingScanner
    {
        get => simulating;
        set => simulating = value;
    }

    internal string Source => pluginCall.Value ? "plugin" : "app";

    internal IDisposable BeginPluginCall()
    {
        pluginCall.Value = true;
        return new PluginCallScope(this);
    }

    // ---- barcode injection ----------------------------------------------------------------------------

    /// <summary>
    /// Queues barcodes for the app's next scans. A scan already waiting in simulation mode gets them at once.
    /// </summary>
    /// <returns>True when a waiting scan received them.</returns>
    internal bool Inject(BarcodeInjection injection)
    {
        TaskCompletionSource<BarcodeInjection>? waiter = null;
        BarcodeInjection? remainder = null;
        lock (gate)
        {
            if (waiting.Count > 0)
            {
                waiter = waiting[0];
                waiting.RemoveAt(0);
                // The waiting scan uses one of the injection's scans; the rest are queued.
                if (injection.UntilCleared || injection.Scans > 1)
                {
                    remainder = injection.UntilCleared ? injection : injection with { Scans = injection.Scans - 1 };
                    queued.Add(remainder);
                }
            }
            else
            {
                queued.Add(injection);
            }
        }

        Publish(new ControlsEvent(
            "barcode_injected",
            "plugin",
            Text: Truncate(string.Join(", ", injection.Barcodes.Select(b => b.Value))),
            Format: string.Join(", ", injection.Barcodes.Select(b => b.Format).Distinct()),
            Count: injection.Barcodes.Count,
            Outcome: waiter is null ? "queued" : "delivered",
            Simulated: true));

        if (waiter is null)
            return false;
        if (waiter.TrySetResult(injection))
            return true;

        // The scan gave up as the barcodes arrived; keep the scan it would have used for the next one.
        lock (gate)
        {
            var index = remainder is null ? -1 : queued.IndexOf(remainder);
            if (index >= 0)
                queued[index] = injection;
            else if (remainder is null)
                queued.Add(injection);
        }
        return false;
    }

    /// <summary>Takes the injection the next scan returns, or null when none is queued.</summary>
    internal BarcodeInjection? TakeInjection()
    {
        lock (gate)
            return TakeInjectionLocked();
    }

    /// <summary>In simulation mode, waits for the next injection.</summary>
    internal async Task<BarcodeInjection?> WaitForInjection(CancellationToken cancellationToken)
    {
        TaskCompletionSource<BarcodeInjection> waiter;
        lock (gate)
        {
            if (TakeInjectionLocked() is { } ready)
                return ready;

            waiter = new TaskCompletionSource<BarcodeInjection>(TaskCreationOptions.RunContinuationsAsynchronously);
            waiting.Add(waiter);
        }

        using (cancellationToken.Register(() =>
        {
            lock (gate)
                waiting.Remove(waiter);
            waiter.TrySetCanceled(cancellationToken);
        }))
        {
            try
            {
                return await waiter.Task.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
        }
    }

    BarcodeInjection? TakeInjectionLocked()
    {
        if (queued.Count == 0)
            return null;
        var next = queued[0];
        if (next.UntilCleared)
            return next;
        if (next.Scans <= 1)
            queued.RemoveAt(0);
        else
            queued[0] = next with { Scans = next.Scans - 1 };
        return next;
    }

    internal IReadOnlyList<BarcodeInjection> Queued
    {
        get
        {
            lock (gate)
                return queued.ToList();
        }
    }

    internal int WaitingScans
    {
        get
        {
            lock (gate)
                return waiting.Count;
        }
    }

    internal int ClearInjections()
    {
        lock (gate)
        {
            var count = queued.Count;
            queued.Clear();
            return count;
        }
    }

    // ---- images ---------------------------------------------------------------------------------------

    internal void ImageLoaded(ImageRequest request, ImageResult? result, TimeSpan elapsed, Exception? exception)
    {
        try
        {
            var origin = result is { Success: true } ? result.Origin : (ImageOrigin?)null;
            long? bytes = result is { Success: true } ? result.ContentLength ?? result.Bytes?.LongLength : null;
            lock (gate)
            {
                if (origin is { } o)
                    imageHits[o] = imageHits.GetValueOrDefault(o) + 1;
                else
                    imageFailures++;
                if (origin == ImageOrigin.Network && bytes is { } b)
                    networkBytes += b;
            }

            if (origin == ImageOrigin.Memory && !Options.RecordMemoryCacheHits)
                return;

            var error = exception ?? result?.Error;
            Events.Publish(new ControlsEvent(
                "image",
                Source,
                Text: Truncate(request.Uri),
                Origin: origin?.ToString().ToLowerInvariant(),
                Outcome: error is OperationCanceledException ? "cancelled" : origin is null ? "error" : "ok",
                DurationMs: Describe.Milliseconds(elapsed),
                Bytes: bytes,
                Error: error is OperationCanceledException ? null : Describe.Error(error)));
        }
        catch (Exception)
        {
            // Never break the app's image load.
        }
    }

    internal ImageStats GetImageStats()
    {
        lock (gate)
        {
            return new ImageStats(
                imageHits.GetValueOrDefault(ImageOrigin.Memory),
                imageHits.GetValueOrDefault(ImageOrigin.Disk),
                imageHits.GetValueOrDefault(ImageOrigin.Network),
                imageFailures,
                networkBytes);
        }
    }

    // ---- other ----------------------------------------------------------------------------------------

    internal void Publish(ControlsEvent evt)
    {
        try
        {
            Events.Publish(evt);
        }
        catch (Exception)
        {
        }
    }

    internal void Clear()
    {
        Events.Clear();
        lock (gate)
        {
            imageHits.Clear();
            imageFailures = 0;
            networkBytes = 0;
        }
    }

    internal string? Truncate(string? text)
        => text is null || text.Length <= Options.MaxTextLength ? text : text[..Options.MaxTextLength] + "…";

    sealed class PluginCallScope(ControlsDevFlowRecorder recorder) : IDisposable
    {
        public void Dispose() => recorder.pluginCall.Value = false;
    }
}

/// <summary>Barcodes the app's next scans return.</summary>
/// <param name="Barcodes">What each scan returns, in order.</param>
/// <param name="Scans">How many scans return them.</param>
/// <param name="UntilCleared">Every scan returns them until <c>clear</c>.</param>
/// <param name="EndScan">End the scan session after returning them, as the user tapping done would.</param>
sealed record BarcodeInjection(IReadOnlyList<DetectedBarcode> Barcodes, int Scans, bool UntilCleared, bool EndScan);

/// <summary>Image load totals, from the <c>image_cache</c> tool.</summary>
/// <param name="MemoryHits">Loads served from memory.</param>
/// <param name="DiskHits">Loads served from the disk cache.</param>
/// <param name="Downloads">Loads that went to the network.</param>
/// <param name="Failures">Loads that failed.</param>
/// <param name="DownloadedBytes">Bytes downloaded.</param>
public sealed record ImageStats(int MemoryHits, int DiskHits, int Downloads, int Failures, long DownloadedBytes);

/// <summary>One entry in the <c>events</c> stream.</summary>
/// <param name="Kind">
/// <c>scan_started</c>, <c>scan_result</c> and <c>scan_ended</c> (an <c>IMediaService</c> scan),
/// <c>barcode_injected</c>, <c>media</c> (a photo, video or gallery pick), <c>image</c> (an image load),
/// <c>image_cache_cleared</c>, <c>toast</c> and <c>toast_shown</c>, <c>simulation_on</c> and <c>simulation_off</c>.
/// </param>
/// <param name="Source"><c>app</c> for the app's own calls, <c>plugin</c> for this plugin's tools.</param>
/// <param name="Method">The method called: the analyzer result type for scans, the <c>IMediaService</c> or <c>IToaster</c> method.</param>
/// <param name="Text">The barcode value, image URI or toast text.</param>
/// <param name="Format">The barcode format, or the formats a scan asked for.</param>
/// <param name="Origin">For images, <c>memory</c>, <c>disk</c> or <c>network</c>.</param>
/// <param name="Simulated">True when a scan returned injected barcodes instead of using the camera.</param>
/// <param name="Outcome">How it ended: a scan's end reason, <c>ok</c>, <c>cancelled</c>, <c>error</c>, <c>shown</c>.</param>
/// <param name="DurationMs">How long it took.</param>
/// <param name="Bytes">For images, the size.</param>
/// <param name="Count">For a scan, how many results it returned; for an injection, how many barcodes.</param>
/// <param name="Error">The exception, when it failed.</param>
public sealed record ControlsEvent(
    string Kind,
    string? Source = null,
    string? Method = null,
    string? Text = null,
    string? Format = null,
    string? Origin = null,
    bool? Simulated = null,
    string? Outcome = null,
    double? DurationMs = null,
    long? Bytes = null,
    int? Count = null,
    string? Error = null);
