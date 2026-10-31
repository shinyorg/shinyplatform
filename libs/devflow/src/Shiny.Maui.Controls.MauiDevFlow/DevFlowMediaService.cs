using System.Diagnostics;
using System.Runtime.CompilerServices;
using Shiny.Controls.Camera;
using Shiny.Maui.Controls.Camera;
using Shiny.Maui.Controls.Camera.Barcode;
using Shiny.Maui.Controls.Camera.Media;
using Shiny.MauiDevFlow;

namespace Shiny.Maui.Controls.MauiDevFlow;

/// <summary>
/// Wraps the app's <see cref="IMediaService"/> so the plugin records scans, photos and picks, and so a
/// barcode scan can return injected barcodes instead of opening the camera. Every other call passes straight
/// through.
/// </summary>
/// <remarks>
/// <para>
/// A barcode scan (<c>ScanBarcodeAsync</c>, <c>ScanBarcodesAsync</c>, or <see cref="ScanAsync{T}"/> for
/// <see cref="DetectedBarcode"/>) returns queued injected barcodes when there are any. With scanner
/// simulation on, it never opens the camera: it waits for <c>inject_barcode</c>, honoring the scan's
/// timeout, cancellation, duplicate filter, result cap and requested formats, and reports how it ended
/// through <see cref="MediaScanOptions.OnEnded"/> as the camera would. Other analyzers (OCR, faces,
/// documents) always use the camera.
/// </para>
/// <para>
/// <see cref="IMediaService"/> has no optional interfaces in the MAUI packages, so the wrapper hides
/// nothing. Code that casts to <c>MediaService</c> gets the wrapper instead; use <see cref="Inner"/>.
/// </para>
/// </remarks>
public sealed class DevFlowMediaService : IMediaService
{
    readonly ControlsDevFlowRecorder recorder;

    internal DevFlowMediaService(IMediaService inner, ControlsDevFlowRecorder recorder)
    {
        Inner = inner;
        this.recorder = recorder;
    }

    /// <summary>The app's media service.</summary>
    public IMediaService Inner { get; }

    /// <summary>True when the camera can be shown, or while scans are simulated.</summary>
    public bool IsCameraSupported => recorder.SimulatingScanner || Inner.IsCameraSupported;

    /// <inheritdoc />
    public MediaServiceOptions Options => Inner.Options;

    /// <summary>The platform's answer, or <see cref="MediaPermissionStatus.Granted"/> without asking while scans are simulated.</summary>
    public Task<MediaPermissionStatus> RequestCameraPermissionAsync(bool includeMicrophone = false, CancellationToken ct = default)
        => recorder.SimulatingScanner && !includeMicrophone
            ? Task.FromResult(MediaPermissionStatus.Granted)
            : Inner.RequestCameraPermissionAsync(includeMicrophone, ct);

    /// <inheritdoc />
    public Task<MediaPermissionStatus> RequestGalleryPermissionAsync(bool forWrite = false, CancellationToken ct = default)
        => Inner.RequestGalleryPermissionAsync(forWrite, ct);

    /// <inheritdoc />
    public Task OpenSettingsAsync() => Inner.OpenSettingsAsync();

    /// <inheritdoc />
    public Task<IReadOnlyList<CameraInfo>> GetAvailableCamerasAsync(CancellationToken ct = default) => Inner.GetAvailableCamerasAsync(ct);

    /// <inheritdoc />
    public Task<MediaPhoto?> TakePhotoAsync(PhotoCaptureOptions? options = null, CancellationToken ct = default)
        => Media(nameof(TakePhotoAsync), () => Inner.TakePhotoAsync(options, ct), p => p is not null);

    /// <inheritdoc />
    public Task<MediaVideo?> RecordVideoAsync(VideoCaptureOptions? options = null, CancellationToken ct = default)
        => Media(nameof(RecordVideoAsync), () => Inner.RecordVideoAsync(options, ct), v => v is not null);

    /// <inheritdoc />
    public Task<MediaPhoto?> PickPhotoAsync(MediaPickOptions? options = null, CancellationToken ct = default)
        => Media(nameof(PickPhotoAsync), () => Inner.PickPhotoAsync(options, ct), p => p is not null);

    /// <inheritdoc />
    public Task<IReadOnlyList<MediaPhoto>> PickPhotosAsync(int maxCount = 10, MediaPickOptions? options = null, CancellationToken ct = default)
        => Media(nameof(PickPhotosAsync), () => Inner.PickPhotosAsync(maxCount, options, ct), p => p.Count > 0);

    /// <inheritdoc />
    public Task<MediaVideo?> PickVideoAsync(MediaPickOptions? options = null, CancellationToken ct = default)
        => Media(nameof(PickVideoAsync), () => Inner.PickVideoAsync(options, ct), v => v is not null);

    /// <inheritdoc />
    public IAsyncEnumerable<T> ScanAsync<T>(MediaScanRequest<T> request, MediaScanOptions? options = null, CancellationToken ct = default)
    {
        if (typeof(T) != typeof(DetectedBarcode))
            return Observe(request, options, ct);

        var injection = recorder.TakeInjection();
        if (injection is not null || recorder.SimulatingScanner)
            return (IAsyncEnumerable<T>)Simulate((MediaScanRequest<DetectedBarcode>)(object)request, options, injection, ct);

        return Observe(request, options, ct);
    }

    /// <summary>A scan answered by injected barcodes: no camera, no permission prompt.</summary>
    async IAsyncEnumerable<DetectedBarcode> Simulate(
        MediaScanRequest<DetectedBarcode> request,
        MediaScanOptions? options,
        BarcodeInjection? injection,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var source = recorder.Source;
        var formats = (request.Analyzer as BarcodeAnalyzer)?.Formats is { Count: > 0 } requested ? requested.ToHashSet() : null;
        var seen = options?.FilterDuplicates == true && request.DuplicateKey is not null ? new HashSet<string>() : null;
        var max = options?.MaxResults;
        var started = Stopwatch.GetTimestamp();
        var count = 0;
        var reason = MediaScanEndReason.Done;
        var suspended = false;
        recorder.Publish(new ControlsEvent("scan_started", source, nameof(DetectedBarcode), Format: Formats(formats), Simulated: true));

        try
        {
            while (true)
            {
                if (injection is null)
                {
                    using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    if (options?.Timeout is { } timeout)
                        idle.CancelAfter(timeout);

                    injection = await recorder.WaitForInjection(idle.Token).ConfigureAwait(false);
                    if (injection is null)
                    {
                        reason = ct.IsCancellationRequested ? MediaScanEndReason.Cancelled : MediaScanEndReason.Timeout;
                        yield break;
                    }
                }

                foreach (var barcode in injection.Barcodes)
                {
                    if (formats is not null && !formats.Contains(barcode.Format))
                    {
                        recorder.Publish(new ControlsEvent("scan_result", source, nameof(DetectedBarcode), recorder.Truncate(barcode.Value), barcode.Format.ToString(), Simulated: true, Outcome: "filtered_format"));
                        continue;
                    }
                    if (seen is not null && !seen.Add(request.DuplicateKey!(barcode)))
                    {
                        recorder.Publish(new ControlsEvent("scan_result", source, nameof(DetectedBarcode), recorder.Truncate(barcode.Value), barcode.Format.ToString(), Simulated: true, Outcome: "filtered_duplicate"));
                        continue;
                    }

                    count++;
                    recorder.Publish(new ControlsEvent("scan_result", source, nameof(DetectedBarcode), recorder.Truncate(barcode.Value), barcode.Format.ToString(), Simulated: true, Outcome: "returned"));
                    suspended = true;
                    yield return barcode;
                    suspended = false;

                    if (count >= max)
                    {
                        reason = MediaScanEndReason.MaxResults;
                        yield break;
                    }
                }

                // A queued or until-cleared injection is one whole scan; a live one ends it only when asked to.
                if (injection.EndScan || injection.UntilCleared || !recorder.SimulatingScanner)
                    yield break;
                injection = null;
            }
        }
        finally
        {
            // The caller breaking out of its await foreach (how ScanBarcodeAsync takes one result) stops the
            // scan, as it closes the camera.
            if (suspended)
                reason = MediaScanEndReason.Stopped;

            recorder.Publish(new ControlsEvent(
                "scan_ended",
                source,
                nameof(DetectedBarcode),
                Simulated: true,
                Outcome: reason.ToString(),
                DurationMs: Describe.Milliseconds(Stopwatch.GetElapsedTime(started)),
                Count: count));
            try
            {
                options?.OnEnded?.Invoke(reason);
            }
            catch (Exception)
            {
                // The app's callback; the camera path would not let it escape the scan either.
            }
        }
    }

    /// <summary>A real scan, recorded as it streams.</summary>
    async IAsyncEnumerable<T> Observe<T>(MediaScanRequest<T> request, MediaScanOptions? options, [EnumeratorCancellation] CancellationToken ct)
    {
        var source = recorder.Source;
        var kind = Describe.TypeName(typeof(T));
        var started = Stopwatch.GetTimestamp();
        var count = 0;
        MediaScanEndReason? reason = null;
        Exception? error = null;

        // The end reason only reaches the caller's callback; chain onto it for the length of this scan.
        options ??= new MediaScanOptions();
        var appCallback = options.OnEnded;
        options.OnEnded = r =>
        {
            reason = r;
            appCallback?.Invoke(r);
        };
        recorder.Publish(new ControlsEvent(
            "scan_started",
            source,
            kind,
            Format: Formats((request.Analyzer as BarcodeAnalyzer)?.Formats),
            Simulated: false));

        var enumerator = Inner.ScanAsync(request, options, ct).GetAsyncEnumerator(ct);
        try
        {
            while (true)
            {
                try
                {
                    if (!await enumerator.MoveNextAsync().ConfigureAwait(false))
                        break;
                }
                catch (Exception ex)
                {
                    error = ex;
                    throw;
                }

                count++;
                var value = enumerator.Current;
                recorder.Publish(new ControlsEvent(
                    "scan_result",
                    source,
                    kind,
                    recorder.Truncate(value is DetectedBarcode barcode ? barcode.Value : Describe.Json(value, recorder.Options.MaxTextLength)),
                    (value as DetectedBarcode)?.Format.ToString(),
                    Simulated: false,
                    Outcome: "returned"));
                yield return value;
            }
        }
        finally
        {
            await enumerator.DisposeAsync().ConfigureAwait(false);
            options.OnEnded = appCallback;
            recorder.Publish(new ControlsEvent(
                "scan_ended",
                source,
                kind,
                Simulated: false,
                Outcome: error is not null ? "error" : reason?.ToString() ?? nameof(MediaScanEndReason.Stopped),
                DurationMs: Describe.Milliseconds(Stopwatch.GetElapsedTime(started)),
                Count: count,
                Error: Describe.Error(error)));
        }
    }

    async Task<T> Media<T>(string method, Func<Task<T>> call, Func<T, bool> returned)
    {
        var source = recorder.Source;
        var started = Stopwatch.GetTimestamp();
        try
        {
            var result = await call().ConfigureAwait(false);
            recorder.Publish(new ControlsEvent("media", source, method, Outcome: Safe(() => returned(result)) ? "returned" : "cancelled", DurationMs: Describe.Milliseconds(Stopwatch.GetElapsedTime(started))));
            return result;
        }
        catch (Exception ex)
        {
            recorder.Publish(new ControlsEvent("media", source, method, Outcome: "error", DurationMs: Describe.Milliseconds(Stopwatch.GetElapsedTime(started)), Error: Describe.Error(ex)));
            throw;
        }
    }

    static bool Safe(Func<bool> check)
    {
        try
        {
            return check();
        }
        catch (Exception)
        {
            return false;
        }
    }

    static string? Formats(IEnumerable<BarcodeFormat>? formats)
        => formats is null ? null : string.Join(", ", formats) is { Length: > 0 } text ? text : null;
}
