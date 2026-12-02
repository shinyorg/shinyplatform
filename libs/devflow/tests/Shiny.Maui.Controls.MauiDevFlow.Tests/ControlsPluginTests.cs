using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Hosting;
using Shiny.Controls.Camera;
using Shiny.Maui.Controls.Camera.Barcode;
using Shiny.Maui.Controls.Camera.Media;
using Shiny.Maui.Controls.Images;
using Shiny.Maui.Controls.MauiDevFlow;
using Shiny.Maui.Controls.Toast;

namespace Shiny.MauiDevFlow.Tests;

public sealed class ControlsPluginTests : IDisposable
{
    const string Ns = ControlsDevFlowExtension.ExtensionNamespace;

    readonly FakeMediaService camera = new();
    readonly FakeImageDownloader downloader = new();
    readonly FakeToaster toaster = new();
    readonly string cacheDirectory = Path.Combine(Path.GetTempPath(), "shiny-controls-devflow-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task InjectedBarcode_IsWhatTheAppsNextScanReturns_WithoutTheCamera()
    {
        await using var host = Start();
        var media = host.Services.GetRequiredService<IMediaService>();

        var injected = await host.CallAsync(Ns, "inject_barcode", new { value = "0123456789012", format = "ean13" });
        Assert.False(injected.GetProperty("delivered").GetBoolean());
        Assert.Equal(1, injected.GetProperty("queued").GetInt32());

        var scanned = await media.ScanBarcodeAsync();

        Assert.NotNull(scanned);
        Assert.Equal("0123456789012", scanned.Value);
        Assert.Equal(BarcodeFormat.Ean13, scanned.Format);
        Assert.Equal(0, camera.Scans);

        var result = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "scan_result");
        Assert.True(result.GetProperty("simulated").GetBoolean());
        Assert.Equal("returned", result.Str("outcome"));
        Assert.Equal("app", result.Str("source"));
        // ScanBarcodeAsync takes the first code and stops, which is how the camera's scan ends too.
        var ended = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "scan_ended");
        Assert.Equal("Stopped", ended.Str("outcome"));
        Assert.Equal(1, ended.GetProperty("count").GetInt32());

        // Used up: the next scan is the camera's.
        Assert.Equal("FROM-CAMERA", (await media.ScanBarcodeAsync())?.Value);
        Assert.Equal(1, camera.Scans);
    }

    [Fact]
    public async Task AnInjection_CanServeSeveralScans_OrEveryScanUntilCleared()
    {
        await using var host = Start();
        var media = host.Services.GetRequiredService<IMediaService>();

        await host.CallAsync(Ns, "inject_barcode", new { value = "TWICE", scans = 2 });
        Assert.Equal("TWICE", (await media.ScanBarcodeAsync())?.Value);
        Assert.Equal("TWICE", (await media.ScanBarcodeAsync())?.Value);
        Assert.Equal("FROM-CAMERA", (await media.ScanBarcodeAsync())?.Value);

        await host.CallAsync(Ns, "inject_barcode", new { value = "ALWAYS", untilCleared = true });
        for (var i = 0; i < 3; i++)
            Assert.Equal("ALWAYS", (await media.ScanBarcodeAsync())?.Value);
        var status = await host.CallAsync(Ns, "status");
        var queued = Assert.Single(status.GetProperty("media").GetProperty("queued").EnumerateArray());
        Assert.Equal(JsonValueKindNull, queued.GetProperty("scansLeft").ValueKind);

        await host.CallAsync(Ns, "clear");
        Assert.Equal("FROM-CAMERA", (await media.ScanBarcodeAsync())?.Value);
    }

    [Fact]
    public async Task SimulatedScanner_WaitsForAnInjection_AndNeverAsksForTheCamera()
    {
        await using var host = Start(o => o.SimulateScanner = true);
        var media = host.Services.GetRequiredService<IMediaService>();
        Assert.True(media.IsCameraSupported);
        Assert.Equal(MediaPermissionStatus.Granted, await media.RequestCameraPermissionAsync());

        var scan = media.ScanBarcodeAsync();
        await WaitUntil(async () => (await host.CallAsync(Ns, "status")).GetProperty("media").GetProperty("waitingScans").GetInt32() == 1);
        Assert.False(scan.IsCompleted);

        var injected = await host.CallAsync(Ns, "inject_barcode", new { value = "https://shinylib.net" });

        Assert.True(injected.GetProperty("delivered").GetBoolean());
        var code = await scan.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("https://shinylib.net", code?.Value);
        Assert.Equal(BarcodeFormat.QrCode, code?.Format);
        Assert.Equal(0, camera.Scans);
    }

    [Fact]
    public async Task SimulatedMultiScan_StaysOpen_FiltersDuplicates_AndEndsAtMaxResults()
    {
        await using var host = Start(o => o.SimulateScanner = true);
        var media = host.Services.GetRequiredService<IMediaService>();
        MediaScanEndReason? ended = null;
        var options = new MediaScanOptions { MaxResults = 3, OnEnded = r => ended = r };

        var collecting = Collect(media.ScanBarcodesAsync(options: options));
        await WaitUntil(async () => (await host.CallAsync(Ns, "status")).GetProperty("media").GetProperty("waitingScans").GetInt32() == 1);
        await host.CallAsync(Ns, "inject_barcode", new { values = new[] { "A", "B" }, endScan = false });
        await WaitUntil(async () => (await host.CallAsync(Ns, "status")).GetProperty("media").GetProperty("waitingScans").GetInt32() == 1);
        await host.CallAsync(Ns, "inject_barcode", new { values = new[] { "B", "C", "D" }, endScan = false });

        var codes = await collecting.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(["A", "B", "C"], codes);
        Assert.Equal(MediaScanEndReason.MaxResults, ended);
        await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "scan_result" && e.Str("outcome") == "filtered_duplicate" && e.Str("text") == "B");
        var end = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "scan_ended");
        Assert.Equal("MaxResults", end.Str("outcome"));
        Assert.Equal(3, end.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task SimulatedScan_SkipsFormatsTheScanDidNotAskFor_AndTimesOutLikeTheCamera()
    {
        await using var host = Start(o => o.SimulateScanner = true);
        var media = host.Services.GetRequiredService<IMediaService>();
        MediaScanEndReason? ended = null;
        await host.CallAsync(Ns, "inject_barcode", new { value = "0123456789012", format = "Ean13", endScan = false });

        var code = await media.ScanBarcodeAsync(
            formats: [BarcodeFormat.QrCode],
            options: new MediaScanOptions { Timeout = TimeSpan.FromMilliseconds(200), OnEnded = r => ended = r });

        Assert.Null(code);
        Assert.Equal(MediaScanEndReason.Timeout, ended);
        var skipped = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "scan_result");
        Assert.Equal("filtered_format", skipped.Str("outcome"));
        var started = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "scan_started");
        Assert.Equal("QrCode", started.Str("format"));
    }

    [Fact]
    public async Task RealScans_AreRecorded_AndTheAppsEndCallbackStillRuns()
    {
        await using var host = Start();
        var media = host.Services.GetRequiredService<IMediaService>();
        camera.Results.Add(new DetectedBarcode("SECOND", BarcodeFormat.QrCode, default));
        MediaScanEndReason? ended = null;
        var options = new MediaScanOptions { OnEnded = r => ended = r };

        var codes = await Collect(media.ScanBarcodesAsync(options: options));

        Assert.Equal(["FROM-CAMERA", "SECOND"], codes);
        Assert.Equal(MediaScanEndReason.Done, ended);
        var end = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "scan_ended");
        Assert.False(end.GetProperty("simulated").GetBoolean());
        Assert.Equal("Done", end.Str("outcome"));
        Assert.Equal(2, end.GetProperty("count").GetInt32());
        var results = (await host.ReadStreamAsync(Ns, "events")).Where(e => e.Str("kind") == "scan_result").ToList();
        Assert.Equal(["FROM-CAMERA", "SECOND"], results.Select(r => r.Str("text")));
        Assert.Equal("Code128", results[0].Str("format"));

        // The callback the plugin chained for the scan is handed back.
        options.OnEnded!(MediaScanEndReason.Cancelled);
        Assert.Equal(MediaScanEndReason.Cancelled, ended);
        Assert.Single(await host.ReadStreamAsync(Ns, "events"), e => e.Str("kind") == "scan_ended");
    }

    [Fact]
    public async Task ShinysRealMediaService_IsWrapped_AndItsFailureReachesTheAppUnchanged()
    {
        // Shiny's MediaService asks for permission on the platform main thread, which a test host doesn't
        // have, so its scan fails here; the plugin records that and passes the exception on untouched.
        await using var host = Start(realCamera: true);
        var media = (DevFlowMediaService)host.Services.GetRequiredService<IMediaService>();
        Assert.IsType<MediaService>(media.Inner);

        var thrown = await Assert.ThrowsAnyAsync<Exception>(() => media.ScanBarcodeAsync());

        Assert.Equal("NotImplementedInReferenceAssemblyException", thrown.GetType().Name);
        var end = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "scan_ended");
        Assert.False(end.GetProperty("simulated").GetBoolean());
        Assert.Equal("error", end.Str("outcome"));
        Assert.Contains("NotImplementedInReferenceAssemblyException", end.Str("error"));
    }

    [Fact]
    public async Task OtherAnalyzers_UseTheCamera_EvenWhileBarcodesAreSimulated()
    {
        await using var host = Start(o => o.SimulateScanner = true);
        var media = host.Services.GetRequiredService<IMediaService>();
        camera.Results.Add("some OCR text");

        var request = new MediaScanRequest<string> { Analyzer = new BarcodeAnalyzer(), Subscribe = _ => { } };
        var texts = await Collect(media.ScanAsync(request));

        Assert.Equal(["some OCR text"], texts);
        Assert.Equal(1, camera.Scans);
        var result = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "scan_result");
        Assert.Equal("String", result.Str("method"));
        Assert.False(result.GetProperty("simulated").GetBoolean());
    }

    [Fact]
    public async Task ImageLoads_AreRecorded_AndTheCacheIsReported()
    {
        await using var host = Start();
        var images = host.Services.GetRequiredService<IImageService>();
        Assert.IsType<DevFlowImageService>(images);

        Assert.True((await images.GetAsync(new ImageRequest("https://example.com/a.png"))).Success);
        Assert.True((await images.GetAsync(new ImageRequest("https://example.com/a.png"))).Success);
        Assert.False((await images.GetAsync(new ImageRequest("https://example.com/broken.png"))).Success);

        var load = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "image" && e.Str("origin") == "network");
        Assert.Equal("https://example.com/a.png", load.Str("text"));
        Assert.Equal(1234, load.GetProperty("bytes").GetInt64());
        Assert.Equal("ok", load.Str("outcome"));
        var failed = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "image" && e.Str("outcome") == "error");
        Assert.Contains("404 Not Found", failed.Str("error"));
        // Memory hits are counted but kept out of the feed by default.
        Assert.DoesNotContain(await host.ReadStreamAsync(Ns, "events"), e => e.Str("origin") == "memory");

        var cache = await host.CallAsync(Ns, "image_cache");
        Assert.Equal(nameof(ImageService), cache.Str("implementation"));
        Assert.Equal(1, cache.GetProperty("memoryItems").GetInt32());
        Assert.Equal(1234, cache.GetProperty("memoryBytes").GetInt64());
        Assert.True(cache.GetProperty("diskBytes").GetInt64() >= 1234);
        Assert.Equal(cacheDirectory, cache.Str("diskDirectory"));
        var loads = cache.GetProperty("loads");
        Assert.Equal(1, loads.GetProperty("memoryHits").GetInt32());
        Assert.Equal(1, loads.GetProperty("downloads").GetInt32());
        Assert.Equal(1, loads.GetProperty("failures").GetInt32());
        Assert.Equal(1234, loads.GetProperty("downloadedBytes").GetInt64());

        await host.CallAsync(Ns, "clear_image_cache");

        cache = await host.CallAsync(Ns, "image_cache");
        Assert.Equal(0, cache.GetProperty("memoryItems").GetInt32());
        Assert.Equal(0, cache.GetProperty("diskBytes").GetInt64());
        var cleared = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "image_cache_cleared");
        Assert.Equal("plugin", cleared.Str("source"));
        Assert.True((await images.GetAsync(new ImageRequest("https://example.com/a.png"))).Success);
        Assert.Equal(3, downloader.Downloads);
    }

    [Fact]
    public async Task MemoryHits_CanBeRecorded()
    {
        await using var host = Start(o => o.RecordMemoryCacheHits = true);
        var images = host.Services.GetRequiredService<IImageService>();

        await images.GetAsync(new ImageRequest("https://example.com/a.png"));
        await images.GetAsync(new ImageRequest("https://example.com/a.png"));

        await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "image" && e.Str("origin") == "memory");
    }

    [Fact]
    public async Task ShowToast_UsesTheAppsToaster()
    {
        await using var host = Start();

        await host.CallAsync(Ns, "show_toast", new { text = "Saved", type = "success" });

        Assert.Equal(["success:Saved"], toaster.Shown);
        var toast = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "toast");
        Assert.Equal("plugin", toast.Str("source"));
        Assert.Equal("SuccessAsync", toast.Str("method"));
        await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "toast_shown" && e.Str("outcome") == "shown");

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "show_toast", new { text = "x", type = "loud" }));
        Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
    }

    [Fact]
    public async Task AppToasts_AreRecorded_AndShinysOwnToasterSaysWhyItCantShowWithoutAWindow()
    {
        await using var host = Start(realToaster: true);
        var appToaster = host.Services.GetRequiredService<IToaster>();
        Assert.IsType<Toaster>(((DevFlowToaster)appToaster).Inner);

        await Assert.ThrowsAsync<InvalidOperationException>(() => appToaster.InfoAsync("from the app"));

        var shown = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "toast_shown");
        Assert.Equal("app", shown.Str("source"));
        Assert.Equal("error", shown.Str("outcome"));
        Assert.Contains("No active window", shown.Str("error"));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "show_toast", new { text = "hi" }));
        Assert.Equal(HttpStatusCode.Conflict, error.StatusCode);
    }

    [Fact]
    public async Task RegisteredBeforeTheLibrary_WrapsNothing_AndSaysSo()
    {
        await using var host = Start(pluginFirst: true);

        var status = await host.CallAsync(Ns, "status");

        Assert.False(status.GetProperty("media").GetProperty("wrapped").GetBoolean());
        Assert.False(status.GetProperty("images").GetProperty("wrapped").GetBoolean());
        Assert.False(status.GetProperty("toaster").GetProperty("wrapped").GetBoolean());
        Assert.Contains("after UseShinyCamera", status.Str("note"));
        Assert.Contains("after UseShinyControls", status.Str("note"));
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "inject_barcode", new { value = "x" }));
        Assert.Equal(HttpStatusCode.Conflict, error.StatusCode);
    }

    [Fact]
    public async Task Status_DescribesTheWrappedServices()
    {
        await using var host = Start();
        await host.CallAsync(Ns, "inject_barcode", new { values = new[] { "1", "2" }, format = "Code128", scans = 2, endScan = false });

        var status = await host.CallAsync(Ns, "status");

        var media = status.GetProperty("media");
        Assert.Equal(nameof(FakeMediaService), media.Str("implementation"));
        Assert.True(media.GetProperty("wrapped").GetBoolean());
        Assert.False(media.GetProperty("simulatingScanner").GetBoolean());
        var queued = Assert.Single(media.GetProperty("queued").EnumerateArray());
        Assert.Equal(["1", "2"], queued.GetProperty("values").EnumerateArray().Select(v => v.GetString()));
        Assert.Equal(["Code128"], queued.GetProperty("formats").EnumerateArray().Select(v => v.GetString()));
        Assert.Equal(2, queued.GetProperty("scansLeft").GetInt32());
        Assert.Equal(nameof(ImageService), status.GetProperty("images").Str("implementation"));
        Assert.Equal(nameof(FakeToaster), status.GetProperty("toaster").Str("implementation"));
        Assert.Null(status.Str("note"));
    }

    [Fact]
    public async Task InjectBarcode_RejectsBadInput()
    {
        await using var host = Start();

        var noValue = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "inject_barcode", new { format = "QrCode" }));
        var badFormat = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "inject_barcode", new { value = "x", format = "Morse" }));

        Assert.Equal(HttpStatusCode.BadRequest, noValue.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badFormat.StatusCode);
        Assert.Equal(0, (await host.CallAsync(Ns, "status")).GetProperty("media").GetProperty("queued").GetArrayLength());
    }

    [Fact]
    public async Task Tools_AreOrdered_AndMarked()
    {
        await using var host = Start();

        var descriptor = await host.GetExtensionAsync(Ns);

        Assert.Equal(
            ["status", "image_cache", "inject_barcode", "simulate_scanner", "clear_image_cache", "show_toast", "clear", "events"],
            descriptor.Tools.Select(t => t.Name));
        Assert.All(descriptor.Tools.Where(t => t.Name is "inject_barcode" or "simulate_scanner" or "clear_image_cache" or "show_toast"),
            t => Assert.True(t.Annotations?.Destructive));
        Assert.All(descriptor.Tools.Where(t => t.Name is "status" or "image_cache"),
            t => Assert.True(t.Annotations?.ReadOnly));
        Assert.Equal("controls", descriptor.ToolPrefix);
    }

    const System.Text.Json.JsonValueKind JsonValueKindNull = System.Text.Json.JsonValueKind.Null;

    static async Task<List<string>> Collect<T>(IAsyncEnumerable<T> source)
    {
        var values = new List<string>();
        await foreach (var value in source)
            values.Add(value is DetectedBarcode barcode ? barcode.Value : value?.ToString() ?? "");
        return values;
    }

    static async Task WaitUntil(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!await condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new Xunit.Sdk.XunitException("Timed out waiting for the condition.");
            await Task.Delay(20);
        }
    }

    PluginHost Start(Action<ControlsDevFlowOptions>? configure = null, bool pluginFirst = false, bool realToaster = false, bool realCamera = false)
    {
        var builder = MauiApp.CreateBuilder(useDefaults: false);
        builder.Services.AddLogging();
        if (pluginFirst)
            builder.Services.AddShinyMauiControlsDevFlow(configure);

        // The library registers its services with TryAdd, so these stand in for the camera, the network and
        // the toast overlay, which need a device.
        if (!realCamera)
            builder.Services.AddSingleton<IMediaService>(camera);
        builder.Services.AddSingleton<IImageDownloader>(downloader);
        if (!realToaster)
            builder.Services.AddSingleton<IToaster>(toaster);
        builder.UseShinyControls(cfg => cfg.ConfigureImages(o => o.CacheDirectory = cacheDirectory));
        builder.UseShinyCamera();

        // What the app adds in a debug build. The agent finds the plugin in the services.
        if (!pluginFirst)
            builder.Services.AddShinyMauiControlsDevFlow(configure);

        return PluginHost.Start(builder.Services.BuildServiceProvider());
    }

    public void Dispose()
    {
        if (Directory.Exists(cacheDirectory))
            Directory.Delete(cacheDirectory, recursive: true);
    }
}
