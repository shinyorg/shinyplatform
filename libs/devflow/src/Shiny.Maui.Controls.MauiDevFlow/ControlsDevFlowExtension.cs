using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls;
using Microsoft.Maui.DevFlow.Extensibility;
using Microsoft.Maui.Graphics;
using Shiny.Controls.Camera;
using Shiny.Maui.Controls.Camera.Media;
using Shiny.Maui.Controls.Images;
using Shiny.Maui.Controls.Toast;
using Shiny.MauiDevFlow;

namespace Shiny.Maui.Controls.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.Maui.Controls. Registered by
/// <see cref="ControlsDevFlowServiceCollectionExtensions.AddShinyMauiControlsDevFlow"/>.
/// </summary>
public sealed class ControlsDevFlowExtension(ControlsDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.Maui.Controls: inject barcodes so the app's next scan returns them without a camera (and a scanner simulation mode for simulators), the image cache with a feed of every image load, and toasts.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.controls";

    const string Category = "controls";

    /// <summary>Tools are published to MCP as <c>ext_controls_*</c>.</summary>
    public override string? ToolPrefix => "controls";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Which Shiny.Maui.Controls services the app uses and whether the plugin sees them: the media service (camera support, scanner simulation, barcodes queued for the next scans, scans waiting for one), the image service and the toaster. Call this first.",
            "GET",
            "/status",
            _ => Task.FromResult(DevFlowResponse.Json(GetStatus())),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "image_cache",
            "The image cache: items and bytes in memory, bytes on disk and where, the configured limits, and how many image loads were served from memory, disk or the network (and failed) since the plugin started or was cleared. Use it to check that images are cached as expected.",
            "GET",
            "/image-cache",
            async request =>
            {
                if (TryGet<IImageService>() is not { } images)
                    return DevFlowResponse.Error("No IImageService is registered. The app must call UseShinyControls.", 409);

                var inner = images is DevFlowImageService wrapped ? wrapped.Inner : images;
                var service = inner as ImageService;
                return DevFlowResponse.Json(new ImageCacheState(
                    Describe.TypeName(inner.GetType()),
                    images is DevFlowImageService,
                    service?.MemoryCache.Count,
                    service?.MemoryCache.SizeInBytes,
                    await inner.GetCacheSizeAsync(request.CancellationToken).ConfigureAwait(false),
                    service?.DiskCache.Root,
                    service?.Options.MaxMemoryCacheBytes,
                    service?.Options.MaxDiskCacheBytes,
                    recorder.GetImageStats()));
            },
            annotations: Tool.Read(Category));

        builder.MapTool(
            "inject_barcode",
            "Makes the app's next barcode scan return these barcodes instead of opening the camera, so an AI agent can test a scanning flow on a simulator. Give value (or values for several codes in one scan) and format. By default only the next scan gets them; set scans for more, or untilCleared=true for every scan until clear. If the app is already scanning in simulation mode, it receives them at once. With endScan=false a multi-code scan stays open for more injections, as if the camera were still pointed at codes.",
            "POST",
            "/inject-barcode",
            request => Task.FromResult(InjectBarcode(request)),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "value": { "type": "string", "description": "The barcode's text." },
                    "values": { "type": "array", "items": { "type": "string" }, "description": "Several barcodes returned by one scan, in order." },
                    "format": { "type": "string", "enum": ["Unknown", "QrCode", "Aztec", "DataMatrix", "Pdf417", "Code128", "Code39", "Code93", "Codabar", "Ean8", "Ean13", "UpcA", "UpcE", "Itf"], "description": "The symbology. Defaults to QrCode. A scan restricted to other formats skips it, as the camera would." },
                    "scans": { "type": "integer", "minimum": 1, "description": "How many scans return these barcodes. Defaults to 1." },
                    "untilCleared": { "type": "boolean", "description": "Every scan returns them until the clear tool runs." },
                    "endScan": { "type": "boolean", "description": "End the scan after returning them, as tapping done would. Defaults to true." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "simulate_scanner",
            "Turns scanner simulation on or off. With it on, barcode scans never open the camera or ask for camera permission: each waits for inject_barcode (or its timeout), so a scanning app runs on a simulator with no camera. Other camera features are not affected.",
            "POST",
            "/simulate-scanner",
            request =>
            {
                if (TryGet<IMediaService>() is not DevFlowMediaService)
                    return Task.FromResult(MediaNotWrapped());

                recorder.SimulatingScanner = request.GetBool("enabled", true);
                recorder.Publish(new ControlsEvent(recorder.SimulatingScanner ? "simulation_on" : "simulation_off", "plugin"));
                return Task.FromResult(DevFlowResponse.Json(new ScannerState(recorder.SimulatingScanner, recorder.Queued.Count, recorder.WaitingScans)));
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "enabled": { "type": "boolean", "description": "True to simulate barcode scans, false to use the camera again. Defaults to true." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear_image_cache",
            "Deletes cached images on disk and in memory, or only the entry for uri, so the next load goes to the network.",
            "POST",
            "/clear-image-cache",
            async request =>
            {
                if (TryGet<IImageService>() is not { } images)
                    return DevFlowResponse.Error("No IImageService is registered. The app must call UseShinyControls.", 409);

                using (recorder.BeginPluginCall())
                {
                    if (request.GetString("uri") is { } uri)
                        await images.ClearCacheAsync(uri, request.CancellationToken).ConfigureAwait(false);
                    else
                        await images.ClearCacheAsync(request.CancellationToken).ConfigureAwait(false);
                }
                return DevFlowResponse.Ok("Cleared");
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "uri": { "type": "string", "description": "Clear only this image. Omit to clear everything." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "show_toast",
            "Shows a toast in the app through its IToaster, as the app would. Returns once it is queued; the events stream says when it was shown.",
            "POST",
            "/show-toast",
            ShowToast,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "required": ["text"],
                  "properties": {
                    "text": { "type": "string" },
                    "type": { "type": "string", "enum": ["plain", "info", "success", "warning", "danger", "critical"], "description": "The toast style. Defaults to plain." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's event feed and image totals, and removes barcodes still queued for scans.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                var removed = recorder.ClearInjections();
                return Task.FromResult(DevFlowResponse.Ok(removed == 0 ? "Cleared" : $"Cleared, and removed {removed} queued barcode injection(s)"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "events",
            "Scans as they happen (started, each result, how it ended, simulated or from the camera), injected barcodes, photos, videos and gallery picks, every image load with where it came from (disk or network; memory hits when enabled), its duration and size, and toasts with when they reached the screen.",
            recorder.Events,
            ["kind", "source", "method", "text", "format", "origin", "simulated", "outcome", "durationMs", "error"]);
    }

    ControlsStatus GetStatus()
    {
        var media = TryGet<IMediaService>();
        var images = TryGet<IImageService>();
        var toaster = TryGet<IToaster>();
        var notes = new List<string>();
        if (media is null)
            notes.Add("No IMediaService is registered, so barcodes can't be injected. Call UseShinyCamera before AddShinyMauiControlsDevFlow.");
        else if (media is not DevFlowMediaService)
            notes.Add("The app's IMediaService was registered after AddShinyMauiControlsDevFlow, so scans are not seen or simulated. Call it after UseShinyCamera.");
        if (images is not null and not DevFlowImageService)
            notes.Add("The app's IImageService was registered after AddShinyMauiControlsDevFlow, so image loads are not recorded. Call it after UseShinyControls.");
        if (toaster is not null and not DevFlowToaster)
            notes.Add("The app's IToaster was registered after AddShinyMauiControlsDevFlow, so toasts are not recorded. Call it after UseShinyControls.");

        var innerMedia = media is DevFlowMediaService wrappedMedia ? wrappedMedia.Inner : media;
        return new ControlsStatus(
            new MediaStatus(
                Implementation(innerMedia),
                media is DevFlowMediaService,
                innerMedia?.IsCameraSupported ?? false,
                recorder.SimulatingScanner,
                recorder.Queued.Select(q => new QueuedBarcodes(q.Barcodes.Select(b => b.Value).ToList(), q.Barcodes.Select(b => b.Format.ToString()).Distinct().ToList(), q.UntilCleared ? null : q.Scans, q.EndScan)).ToList(),
                recorder.WaitingScans),
            new ServiceStatus(Implementation(images is DevFlowImageService wi ? wi.Inner : images), images is DevFlowImageService),
            new ServiceStatus(Implementation(toaster is DevFlowToaster wt ? wt.Inner : toaster), toaster is DevFlowToaster),
            recorder.Events.LastSequence,
            notes.Count == 0 ? null : string.Join(" ", notes));
    }

    DevFlowResponse InjectBarcode(DevFlowRequest request)
    {
        if (TryGet<IMediaService>() is not DevFlowMediaService)
            return MediaNotWrapped();

        var values = new List<string>();
        if (request.GetString("value") is { } single)
            values.Add(single);
        if (request.BodyJson is { ValueKind: JsonValueKind.Object } body
            && body.TryGetProperty("values", out var list)
            && list.ValueKind == JsonValueKind.Array)
        {
            values.AddRange(list.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString()!));
        }
        if (values.Count == 0)
            return DevFlowResponse.Error("value or values is required");

        var format = BarcodeFormat.QrCode;
        if (request.GetString("format") is { } formatName && !Enum.TryParse(formatName, ignoreCase: true, out format))
            return DevFlowResponse.Error($"Unknown format {formatName}. Formats: {string.Join(", ", Enum.GetNames<BarcodeFormat>())}");

        var scans = request.GetInt("scans", 1);
        if (scans < 1)
            return DevFlowResponse.Error("scans must be 1 or more");

        var injection = new BarcodeInjection(
            values.Select(v => new DetectedBarcode(v, format, RectF.Zero)).ToList(),
            scans,
            request.GetBool("untilCleared"),
            request.GetBool("endScan", true));
        var delivered = recorder.Inject(injection);

        return DevFlowResponse.Json(new InjectionResult(
            delivered,
            recorder.Queued.Count,
            recorder.SimulatingScanner,
            delivered ? null : recorder.SimulatingScanner
                ? "Queued: no scan is waiting. The app's next barcode scan returns these."
                : "Queued: the app's next barcode scan returns these instead of opening the camera. A scan already showing the camera is not affected; turn on simulate_scanner to answer scans as they start."));
    }

    async Task<DevFlowResponse> ShowToast(DevFlowRequest request)
    {
        if (TryGet<IToaster>() is not { } toaster)
            return DevFlowResponse.Error("No IToaster is registered. The app must call UseShinyControls.", 409);
        if (request.GetString("text") is not { } text)
            return DevFlowResponse.Error("text is required");

        Func<Task<IDisposable>> show = (request.GetString("type") ?? "plain").ToLowerInvariant() switch
        {
            "plain" => () => toaster.ShowAsync(text),
            "info" => () => toaster.InfoAsync(text),
            "success" => () => toaster.SuccessAsync(text),
            "warning" => () => toaster.WarningAsync(text),
            "danger" => () => toaster.DangerAsync(text),
            "critical" => () => toaster.CriticalAsync(text),
            var other => () => throw new ArgumentException($"Unknown toast type {other}")
        };

        try
        {
            // The toast is queued on the UI thread; the tool doesn't wait for it to show, which can take as
            // long as the toasts queued ahead of it.
            await OnMainThread(() =>
            {
                using (recorder.BeginPluginCall())
                {
                    var shown = show();
                    // A toast that can't be queued (no window yet) fails at once; report that rather than "queued".
                    if (shown.IsFaulted)
                        throw shown.Exception!.GetBaseException();
                    _ = shown.ContinueWith(static t => t.Exception, TaskScheduler.Default);
                }
            }).ConfigureAwait(false);
        }
        catch (ArgumentException ex)
        {
            return DevFlowResponse.Error(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return DevFlowResponse.Error($"The toast can't be shown: {ex.Message}", 409);
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"The toast failed: {Describe.Error(ex)}", 500);
        }
        return DevFlowResponse.Ok("Queued");
    }

    static Task OnMainThread(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || !dispatcher.IsDispatchRequired)
        {
            action();
            return Task.CompletedTask;
        }
        return dispatcher.DispatchAsync(action);
    }

    T? TryGet<T>() where T : class
    {
        try
        {
            return services.GetService<T>();
        }
        catch (Exception)
        {
            return null;
        }
    }

    static string? Implementation(object? service) => service is null ? null : Describe.TypeName(service.GetType());

    static DevFlowResponse MediaNotWrapped() => DevFlowResponse.Error(
        "The app's IMediaService is not wrapped by the plugin: none was registered when AddShinyMauiControlsDevFlow ran, or one registered after it replaced the wrapper. Call it after UseShinyCamera.",
        409);
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="Media">The camera and scanning service.</param>
/// <param name="Images">The image service.</param>
/// <param name="Toaster">The toaster.</param>
/// <param name="EventsPublished">Sequence of the newest event.</param>
/// <param name="Note">What the plugin can't see, when something is missing.</param>
public sealed record ControlsStatus(MediaStatus Media, ServiceStatus Images, ServiceStatus Toaster, long EventsPublished, string? Note);

/// <summary>The media service, from the <c>status</c> tool.</summary>
/// <param name="Implementation">The app's media service type, or null when none is registered.</param>
/// <param name="Wrapped">True when the plugin records scans and can inject barcodes.</param>
/// <param name="CameraSupported">Whether the real service can show the camera.</param>
/// <param name="SimulatingScanner">True while barcode scans wait for injected barcodes instead of the camera.</param>
/// <param name="Queued">Barcodes waiting for the next scans.</param>
/// <param name="WaitingScans">Simulated scans waiting for <c>inject_barcode</c>.</param>
public sealed record MediaStatus(string? Implementation, bool Wrapped, bool CameraSupported, bool SimulatingScanner, IReadOnlyList<QueuedBarcodes> Queued, int WaitingScans);

/// <summary>Barcodes queued by <c>inject_barcode</c>.</summary>
/// <param name="Values">The values one scan returns.</param>
/// <param name="Formats">Their formats.</param>
/// <param name="ScansLeft">How many more scans get them, or null until cleared.</param>
/// <param name="EndScan">Whether the scan ends after returning them.</param>
public sealed record QueuedBarcodes(IReadOnlyList<string> Values, IReadOnlyList<string> Formats, int? ScansLeft, bool EndScan);

/// <summary>A service the plugin wraps.</summary>
/// <param name="Implementation">The app's implementation type, or null when none is registered.</param>
/// <param name="Wrapped">True when the plugin records it.</param>
public sealed record ServiceStatus(string? Implementation, bool Wrapped);

/// <summary>Result of the <c>image_cache</c> tool.</summary>
/// <param name="Implementation">The app's image service type.</param>
/// <param name="Wrapped">True when image loads are recorded.</param>
/// <param name="MemoryItems">Images held in memory; null for a custom service.</param>
/// <param name="MemoryBytes">Bytes held in memory; null for a custom service.</param>
/// <param name="DiskBytes">Bytes on disk.</param>
/// <param name="DiskDirectory">Where the disk cache is; null for a custom service.</param>
/// <param name="MaxMemoryBytes">The memory limit.</param>
/// <param name="MaxDiskBytes">The disk limit.</param>
/// <param name="Loads">Image loads by where they were served from.</param>
public sealed record ImageCacheState(
    string Implementation,
    bool Wrapped,
    int? MemoryItems,
    long? MemoryBytes,
    long DiskBytes,
    string? DiskDirectory,
    long? MaxMemoryBytes,
    long? MaxDiskBytes,
    ImageStats Loads);

/// <summary>Result of the <c>inject_barcode</c> tool.</summary>
/// <param name="Delivered">True when a scan in progress received the barcodes.</param>
/// <param name="Queued">Injections waiting for scans.</param>
/// <param name="SimulatingScanner">Whether scanner simulation is on.</param>
/// <param name="Note">What happens next.</param>
public sealed record InjectionResult(bool Delivered, int Queued, bool SimulatingScanner, string? Note);

/// <summary>Result of the <c>simulate_scanner</c> tool.</summary>
public sealed record ScannerState(bool Simulating, int Queued, int WaitingScans);
