using System.Diagnostics;
using Shiny.Maui.Controls.Images;

namespace Shiny.Maui.Controls.MauiDevFlow;

/// <summary>
/// Wraps the app's <see cref="IImageService"/> so every image load is recorded with where it came from
/// (memory, disk or network), how long it took and its size. Everything passes straight through.
/// </summary>
/// <remarks>
/// <see cref="IImageService"/> has no optional interfaces, so the wrapper hides nothing from
/// <c>ShinyImage</c>. Code that casts to <c>ImageService</c> (to read its caches) gets the wrapper instead;
/// use <see cref="Inner"/>.
/// </remarks>
public sealed class DevFlowImageService : IImageService
{
    readonly ControlsDevFlowRecorder recorder;

    internal DevFlowImageService(IImageService inner, ControlsDevFlowRecorder recorder)
    {
        Inner = inner;
        this.recorder = recorder;
    }

    /// <summary>The app's image service.</summary>
    public IImageService Inner { get; }

    /// <inheritdoc />
    public async Task<ImageResult> GetAsync(ImageRequest request, IProgress<ImageLoadProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var result = await Inner.GetAsync(request, progress, cancellationToken).ConfigureAwait(false);
            recorder.ImageLoaded(request, result, Stopwatch.GetElapsedTime(started), null);
            return result;
        }
        catch (Exception ex)
        {
            recorder.ImageLoaded(request, null, Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task ClearCacheAsync(CancellationToken cancellationToken = default)
    {
        await Inner.ClearCacheAsync(cancellationToken).ConfigureAwait(false);
        recorder.Publish(new ControlsEvent("image_cache_cleared", recorder.Source, nameof(ClearCacheAsync)));
    }

    /// <inheritdoc />
    public async Task ClearCacheAsync(string uri, CancellationToken cancellationToken = default)
    {
        await Inner.ClearCacheAsync(uri, cancellationToken).ConfigureAwait(false);
        recorder.Publish(new ControlsEvent("image_cache_cleared", recorder.Source, nameof(ClearCacheAsync), recorder.Truncate(uri)));
    }

    /// <inheritdoc />
    public Task<long> GetCacheSizeAsync(CancellationToken cancellationToken = default) => Inner.GetCacheSizeAsync(cancellationToken);

    /// <summary>
    /// Passes through. The images it fetches are not recorded one by one: the service loads them internally,
    /// past this wrapper.
    /// </summary>
    public Task PrefetchAsync(IEnumerable<string> uris, CancellationToken cancellationToken = default) => Inner.PrefetchAsync(uris, cancellationToken);
}
