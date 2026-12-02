# Shiny.Maui.Controls.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for
[Shiny.Maui.Controls](https://shinylib.net/controls/). While a .NET MAUI app runs, the `maui devflow`
CLI, MCP clients and the DevFlow Inspector can make the app's next barcode scan return a chosen code
(no camera needed, so scanning flows run on a simulator), see the image cache and every image load, and
show and follow toasts.

```csharp
#if DEBUG
builder.Services.AddShinyMauiControlsDevFlow(); // after UseShinyControls and UseShinyCamera
builder.AddMauiDevFlowAgent();
#endif
```

| Tool | |
|---|---|
| `status` | The media service (camera support, scanner simulation, barcodes queued, scans waiting), image service and toaster, and whether the plugin sees each |
| `image_cache` | Items and bytes in memory, bytes on disk and where, the limits, and loads served from memory, disk and network, and failures |
| `inject_barcode` | Queues `value` (or `values`) with a `format` for the app's next scan, or `scans` scans, or every scan `untilCleared`; a scan waiting in simulation mode gets it at once (changes app state) |
| `simulate_scanner` | Turns scanner simulation on or off: barcode scans never open the camera or ask for permission, and wait for `inject_barcode` (changes app state) |
| `clear_image_cache` | Deletes cached images, or one `uri` (changes app state) |
| `show_toast` | Shows a toast through the app's `IToaster`: plain, info, success, warning, danger or critical (changes app state) |
| `clear` | Empties the plugin's event feed and image totals, and removes queued barcodes |

The `events` stream has:

- `scan_started`, `scan_result` and `scan_ended` for every `IMediaService` scan: the analyzer, the formats
  asked for, each result (`returned`, or `filtered_format` / `filtered_duplicate` for injected codes the
  scan would not accept), how it ended (`Done`, `Stopped`, `MaxResults`, `Timeout`, `Cancelled`,
  `PermissionDenied`, `CameraUnavailable`, or `error`), the count and the duration. `simulated` is true
  when injected barcodes answered the scan.
- `barcode_injected`, `media` (photos, videos and gallery picks: returned or cancelled), `image` (each
  load with origin `disk` or `network`, duration, bytes, or the error), `image_cache_cleared`, `toast` and
  `toast_shown`.

```bash
maui devflow extensions call org.shiny.controls inject_barcode '{"value":"0123456789012","format":"Ean13"}'
maui devflow extensions watch org.shiny.controls events
```

MCP tools: `ext_controls_status`, `ext_controls_image_cache`, `ext_controls_inject_barcode`,
`ext_controls_simulate_scanner`, `ext_controls_clear_image_cache`, `ext_controls_show_toast`,
`ext_controls_clear`, `ext_controls_events`.

## Testing a scanning flow without a camera

Two ways, depending on whether the agent knows the code before the app scans:

- **Queue it first.** `inject_barcode` with the code, then make the app scan (tap its scan button). The
  scan returns the code at once, with no camera and no permission prompt. Without `simulate_scanner`, scans
  with nothing queued still use the camera.
- **Answer it live.** `simulate_scanner`, then make the app scan; the scan waits, as if the camera were
  looking for a code, until `inject_barcode` answers it. For a multi-code scan (`ScanBarcodesAsync`), pass
  `endScan=false` to keep it open for more, and the scan's duplicate filter, `MaxResults` and `Timeout`
  apply as they do with the camera. `IsCameraSupported` is true and camera permission is granted without
  asking while simulation is on. Turn it on at startup with `o.SimulateScanner = true`.

The app's `MediaScanOptions.OnEnded` gets the end reason either way. Codes come back with an empty bounding
box.

## How it records

`AddShinyMauiControlsDevFlow` wraps the registered `IMediaService`, `IImageService` and `IToaster`. None of
them has optional interfaces in the MAUI packages, so the wrappers hide nothing from Shiny's controls; code
that casts to `MediaService` or `ImageService` gets the wrapper instead and should use
`DevFlowMediaService.Inner` or `DevFlowImageService.Inner`. Shiny registers these services with `TryAdd`,
so call the plugin after `UseShinyControls` and `UseShinyCamera`: called before, there is nothing to wrap,
and `status` says which services the plugin can't see. Images served from memory are counted but left out
of the feed unless `o.RecordMemoryCacheHits = true`, since a scrolling list hits the memory cache for every
cell.

## What the plugin can't see

| Gap | Why | Upstream change that would fix it |
|---|---|---|
| Scans by a `CameraView` placed in XAML with a `BarcodeAnalyzer` | Only scans through `IMediaService` pass the plugin; a page's own `CameraView` sends results straight to its analyzer's callback | controls: `FrameAnalyzer.InjectResult` to feed a result to a live analyzer, or an optional `ICameraFrameSource` to replace the camera feed |
| Simulated OCR, face, document and card scans | Injection covers barcodes only; other analyzers always use the camera | controls: the same `InjectResult`, which is analyzer-agnostic |
| The scan modal itself | A simulated scan never presents `MediaCapturePage`, so its reticle and chrome aren't exercised, and `MediaServiceOptions` modal hooks don't run | controls: `ICameraFrameSource`, so the real modal runs on injected frames |
| How each download went | The plugin wraps `IImageService`, so it sees origin, duration, size and errors, but not HTTP status, 304 revalidation or time spent queued | controls: an image load observer (or `ActivitySource`) in `ImageService` |
| Images loaded by `PrefetchAsync`, or by a `ShinyImage` with no `MauiContext` | Prefetch loads internally past the wrapper; a context-less `ShinyImage` uses a static fallback service | controls: the same load observer |
| Which images are cached | `DiskImageCache` and `MemoryImageCache` don't enumerate their entries; only counts and sizes are public | controls: entry enumeration on the caches |
| When a toast is dismissed, and why | `IToaster` returns a handle when the toast shows, and nothing when it closes | controls: a closed result on the toast handle (the unreleased snackbar API returns one) |
