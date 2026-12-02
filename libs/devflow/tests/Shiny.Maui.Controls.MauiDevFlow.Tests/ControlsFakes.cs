using System.Runtime.CompilerServices;
using Microsoft.Maui.Graphics;
using Shiny.Controls.Camera;
using Shiny.Maui.Controls.Camera;
using Shiny.Maui.Controls.Camera.Media;
using Shiny.Maui.Controls.Images;
using Shiny.Maui.Controls.Toast;

namespace Shiny.MauiDevFlow.Tests;

/// <summary>Stands in for the camera: each scan returns <see cref="Results"/>.</summary>
sealed class FakeMediaService : IMediaService
{
    public int Scans;
    public List<object> Results { get; } = [new DetectedBarcode("FROM-CAMERA", BarcodeFormat.Code128, RectF.Zero)];
    public bool IsCameraSupported => false;
    public MediaServiceOptions Options { get; } = new();

    public Task<MediaPermissionStatus> RequestCameraPermissionAsync(bool includeMicrophone = false, CancellationToken ct = default) => Task.FromResult(MediaPermissionStatus.Denied);
    public Task<MediaPermissionStatus> RequestGalleryPermissionAsync(bool forWrite = false, CancellationToken ct = default) => Task.FromResult(MediaPermissionStatus.Denied);
    public Task OpenSettingsAsync() => Task.CompletedTask;
    public Task<IReadOnlyList<CameraInfo>> GetAvailableCamerasAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CameraInfo>>([]);
    public Task<MediaPhoto?> TakePhotoAsync(PhotoCaptureOptions? options = null, CancellationToken ct = default) => Task.FromResult<MediaPhoto?>(null);
    public Task<MediaVideo?> RecordVideoAsync(VideoCaptureOptions? options = null, CancellationToken ct = default) => Task.FromResult<MediaVideo?>(null);
    public Task<MediaPhoto?> PickPhotoAsync(MediaPickOptions? options = null, CancellationToken ct = default) => Task.FromResult<MediaPhoto?>(null);
    public Task<IReadOnlyList<MediaPhoto>> PickPhotosAsync(int maxCount = 10, MediaPickOptions? options = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<MediaPhoto>>([]);
    public Task<MediaVideo?> PickVideoAsync(MediaPickOptions? options = null, CancellationToken ct = default) => Task.FromResult<MediaVideo?>(null);

    public async IAsyncEnumerable<T> ScanAsync<T>(MediaScanRequest<T> request, MediaScanOptions? options = null, [EnumeratorCancellation] CancellationToken ct = default)
    {
        Scans++;
        await Task.Yield();
        try
        {
            foreach (var result in Results.OfType<T>())
                yield return result;
        }
        finally
        {
            options?.OnEnded?.Invoke(MediaScanEndReason.Done);
        }
    }
}

/// <summary>Serves image bytes without a network.</summary>
sealed class FakeImageDownloader : IImageDownloader
{
    public int Downloads;

    public Task<ImageDownloadResult> DownloadAsync(ImageRequest request, CancellationToken cancellationToken)
    {
        Downloads++;
        if (request.Uri.Contains("broken", StringComparison.Ordinal))
            throw new HttpRequestException("404 Not Found");

        var bytes = new byte[1234];
        return Task.FromResult(new ImageDownloadResult(new MemoryStream(bytes), bytes.Length, "image/png"));
    }
}

/// <summary>Records toasts instead of drawing them.</summary>
sealed class FakeToaster : IToaster
{
    public List<string> Shown { get; } = [];

    public Task<IDisposable> ShowAsync(string text) => Add($"show:{text}");
    public Task<IDisposable> ShowAsync(string text, Action<ToastConfig> configure) => Add($"show:{text}");
    public Task<IDisposable> InfoAsync(string text, Action<ToastConfig>? configure = null) => Add($"info:{text}");
    public Task<IDisposable> SuccessAsync(string text, Action<ToastConfig>? configure = null) => Add($"success:{text}");
    public Task<IDisposable> WarningAsync(string text, Action<ToastConfig>? configure = null) => Add($"warning:{text}");
    public Task<IDisposable> DangerAsync(string text, Action<ToastConfig>? configure = null) => Add($"danger:{text}");
    public Task<IDisposable> CriticalAsync(string text, Action<ToastConfig>? configure = null) => Add($"critical:{text}");

    Task<IDisposable> Add(string toast)
    {
        Shown.Add(toast);
        return Task.FromResult<IDisposable>(new MemoryStream());
    }
}
