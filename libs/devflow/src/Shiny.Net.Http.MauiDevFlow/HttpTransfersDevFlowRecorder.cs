using System.Collections.Concurrent;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.Extensions.Stores.Repositories;
using Shiny.MauiDevFlow;

namespace Shiny.Net.Http.MauiDevFlow;

/// <summary>
/// Records what happens to the app's HTTP transfers. A singleton from app startup, so transfers that
/// complete or fail before the DevFlow agent starts (including in a background launch) are kept.
/// </summary>
/// <remarks>
/// Three sources feed it: the plugin's extra <see cref="IHttpTransferDelegate"/> (completions and failures,
/// with the HTTP status code, from app start), and, once the agent has started the plugin, the manager's
/// <see cref="IHttpTransferManager.UpdateReceived"/> (progress, pause, cancel) and the transfer
/// repository's <c>ActionOccurred</c> (queued, status changes the manager raises no event for, cancel-all).
/// Every entry point swallows its own failures: a recorder problem never reaches Shiny or the app.
/// </remarks>
public sealed class HttpTransfersDevFlowRecorder
{
    /// <summary>Identifiers of transfers queued by the <c>queue_test</c> tool start with this.</summary>
    internal const string TestPrefix = "devflow-test-";

    readonly ConcurrentDictionary<string, Track> tracks = new(StringComparer.Ordinal);
    readonly TimeProvider time;
    readonly object gate = new();
    int completed;
    int failed;
    int canceled;
    string? lastError;
    DateTimeOffset? lastErrorAt;

    internal HttpTransfersDevFlowRecorder(HttpTransfersDevFlowOptions options, TimeProvider? time = null)
    {
        Options = options;
        this.time = time ?? TimeProvider.System;
        Events = new DevFlowEventStream<TransferEvent>(options.Capacity);
    }

    internal HttpTransfersDevFlowOptions Options { get; }

    /// <summary>Every transfer queued, progressing, paused, resumed, cancelled, completed or failed, oldest first.</summary>
    public DevFlowEventStream<TransferEvent> Events { get; }

    internal int CompletedCount => Volatile.Read(ref completed);
    internal int FailedCount => Volatile.Read(ref failed);
    internal int CanceledCount => Volatile.Read(ref canceled);

    internal (string? Error, DateTimeOffset? At) LastError
    {
        get
        {
            lock (gate)
                return (lastError, lastErrorAt);
        }
    }

    // ---- extra delegate: from app start ----

    internal void Completed(HttpTransferRequest request)
    {
        try
        {
            Interlocked.Increment(ref completed);
            tracks.TryRemove(request.Identifier, out var track);
            var (transferred, total) = track?.LastBytes ?? (null, null);
            Publish("completed", request, HttpTransferState.Completed, transferred, total, null, null, null);
        }
        catch
        {
            // Never let the recorder fail Shiny's delegate loop.
        }
    }

    internal void Failed(HttpTransferRequest request, int statusCode, Exception? exception)
    {
        try
        {
            Interlocked.Increment(ref failed);
            tracks.TryRemove(request.Identifier, out var track);
            var error = Describe.Error(exception) ?? "(no exception)";
            lock (gate)
            {
                lastError = $"{request.Identifier}: {(statusCode == 0 ? "" : $"HTTP {statusCode} ")}{error}";
                lastErrorAt = time.GetUtcNow();
            }
            var (transferred, total) = track?.LastBytes ?? (null, null);
            Publish("failed", request, HttpTransferState.Error, transferred, total, null, statusCode == 0 ? null : statusCode, error);
        }
        catch
        {
        }
    }

    // ---- manager.UpdateReceived: while the plugin runs ----

    internal void OnUpdate(HttpTransferResult result)
    {
        try
        {
            switch (result.Status)
            {
                case HttpTransferState.InProgress:
                    OnProgress(result.Request, result.Progress);
                    break;

                case HttpTransferState.Canceled:
                    tracks.TryRemove(result.Request.Identifier, out _);
                    Interlocked.Increment(ref canceled);
                    Publish("canceled", result.Request, HttpTransferState.Canceled, null, null, null, null, null);
                    break;

                case HttpTransferState.Completed:
                case HttpTransferState.Error:
                    // The plugin's delegate already reported these, with the HTTP status code. Every Shiny
                    // manager runs the delegates before raising UpdateReceived.
                    break;

                case HttpTransferState.Unknown:
                    break;

                default:
                    OnStatus(result.Request, result.Status, result.Progress.BytesTransferred, result.Progress.BytesToTransfer);
                    break;
            }
        }
        catch
        {
        }
    }

    // ---- repository.ActionOccurred: while the plugin runs ----

    internal void OnRepositoryAction(RepositoryAction action, Type entityType, IRepositoryEntity? entity)
    {
        try
        {
            if (entityType != typeof(HttpTransfer))
                return;

            switch (action)
            {
                case RepositoryAction.Add when entity is HttpTransfer added:
                    var track = tracks.GetOrAdd(added.Identifier, _ => new Track());
                    lock (track)
                    {
                        track.Status = added.Status;
                        track.LastBytes = (added.BytesTransferred, added.BytesToTransfer);
                    }
                    Publish("queued", added.Request, added.Status, added.BytesTransferred, added.BytesToTransfer, null, null, null);
                    break;

                case RepositoryAction.Update when entity is HttpTransfer updated:
                    OnStatus(updated.Request, updated.Status, updated.BytesTransferred, updated.BytesToTransfer);
                    break;

                case RepositoryAction.Remove when entity is not null:
                    tracks.TryRemove(entity.Identifier, out _);
                    break;

                case RepositoryAction.Clear:
                    // CancelAll on the HttpClient manager clears the store without raising UpdateReceived.
                    var count = tracks.Count;
                    tracks.Clear();
                    Events.Publish(new TransferEvent("cleared", null, null, null, null, null, null, null, null, null, null, null, null, count, Test: false));
                    break;
            }
        }
        catch
        {
        }
    }

    /// <summary>The speed the plugin last saw or worked out for a transfer, with when.</summary>
    internal (long? BytesPerSecond, DateTimeOffset? At) GetSpeed(string identifier)
    {
        if (!tracks.TryGetValue(identifier, out var track))
            return (null, null);
        lock (track)
            return (track.BytesPerSecond, track.SpeedAt);
    }

    internal void Clear()
    {
        Interlocked.Exchange(ref completed, 0);
        Interlocked.Exchange(ref failed, 0);
        Interlocked.Exchange(ref canceled, 0);
        lock (gate)
        {
            lastError = null;
            lastErrorAt = null;
        }
        // Live transfer state is kept, so progress throttling and pause/resume detection carry on.
        Events.Clear();
    }

    void OnProgress(HttpTransferRequest request, TransferProgress progress)
    {
        // A running transfer that was paused has resumed.
        OnStatus(request, HttpTransferState.InProgress, progress.BytesTransferred, progress.BytesToTransfer);

        var track = tracks.GetOrAdd(request.Identifier, _ => new Track());
        var now = time.GetUtcNow();
        var percent = Percent(progress.BytesTransferred, progress.BytesToTransfer);
        long? speed;
        bool publish;

        lock (track)
        {
            // Shiny reports a speed on Apple and the HttpClient manager (every 2s); work one out otherwise.
            if (progress.BytesPerSecond > 0)
            {
                track.BytesPerSecond = progress.BytesPerSecond;
                track.SpeedAt = now;
            }
            else if (track.SampleAt is { } sampleAt && progress.BytesTransferred > track.SampleBytes && (now - sampleAt).TotalSeconds >= 0.2)
            {
                track.BytesPerSecond = (long)((progress.BytesTransferred - track.SampleBytes) / (now - sampleAt).TotalSeconds);
                track.SpeedAt = now;
            }
            track.SampleAt = now;
            track.SampleBytes = progress.BytesTransferred;
            track.LastBytes = (progress.BytesTransferred, progress.BytesToTransfer);
            speed = track.BytesPerSecond;

            var step = Math.Max(1, Options.ProgressStepPercent);
            var bucket = percent is { } p ? (int)(p / step) : -1;
            publish = track.PublishedAt is not { } publishedAt
                || (percent >= 100 && track.PublishedPercent < 100)
                || bucket > track.PublishedBucket
                || now - publishedAt >= Options.ProgressInterval;

            if (publish)
            {
                track.PublishedAt = now;
                track.PublishedBucket = bucket;
                track.PublishedPercent = percent;
            }
        }

        if (publish)
            Publish("progress", request, HttpTransferState.InProgress, progress.BytesTransferred, progress.BytesToTransfer, speed, null, null);
    }

    void OnStatus(HttpTransferRequest request, HttpTransferState status, long transferred, long? total)
    {
        var track = tracks.GetOrAdd(request.Identifier, _ => new Track());
        HttpTransferState? previous;
        lock (track)
        {
            previous = track.Status;
            if (previous == status)
                return;
            track.Status = status;
            track.LastBytes = (transferred, total);
        }

        string? kind = null;
        if (IsPaused(status))
            kind = "paused";
        else if (previous is { } p && IsPaused(p) && status is HttpTransferState.Pending or HttpTransferState.InProgress)
            kind = "resumed";

        if (kind is not null)
            Publish(kind, request, status, transferred, total, null, null, null);
    }

    void Publish(string kind, HttpTransferRequest request, HttpTransferState status, long? transferred, long? total, long? speed, int? statusCode, string? error)
        => Events.Publish(new TransferEvent(
            kind,
            request.Identifier,
            request.Uri,
            Method(request),
            Direction(request.Type),
            request.Type,
            status,
            transferred is { } t ? Percent(t, total) : null,
            transferred,
            total,
            speed,
            statusCode,
            error,
            Count: null,
            IsTest(request.Identifier)));

    internal static bool IsPaused(HttpTransferState status)
        => status is HttpTransferState.Paused or HttpTransferState.PausedByNoNetwork or HttpTransferState.PausedByCostedNetwork;

    internal static double? Percent(long transferred, long? total)
        => total is > 0 ? Math.Round(100.0 * transferred / total.Value, 1) : null;

    internal static string Direction(TransferType type) => type == TransferType.Download ? "download" : "upload";

    internal static string Method(HttpTransferRequest request)
    {
        try
        {
            return request.GetHttpMethod().Method;
        }
        catch
        {
            return request.HttpMethod ?? "?";
        }
    }

    internal static bool IsTest(string identifier) => identifier.StartsWith(TestPrefix, StringComparison.Ordinal);

    sealed class Track
    {
        public HttpTransferState? Status;
        public (long? Transferred, long? Total) LastBytes;
        public DateTimeOffset? PublishedAt;
        public int PublishedBucket = -1;
        public double? PublishedPercent;
        public DateTimeOffset? SampleAt;
        public long SampleBytes;
        public long? BytesPerSecond;
        public DateTimeOffset? SpeedAt;
    }
}

/// <summary>One entry in the <c>events</c> stream.</summary>
/// <param name="Kind"><c>queued</c>, <c>progress</c>, <c>paused</c>, <c>resumed</c>, <c>canceled</c>, <c>completed</c>, <c>failed</c>, or <c>cleared</c> (every transfer removed at once by CancelAll).</param>
/// <param name="Id">The transfer identifier.</param>
/// <param name="Uri">The remote URI.</param>
/// <param name="Method">The HTTP method.</param>
/// <param name="Direction"><c>upload</c> or <c>download</c>.</param>
/// <param name="Type">The Shiny transfer type.</param>
/// <param name="Status">The transfer state after this event. For <c>paused</c>, says why: Paused, PausedByNoNetwork or PausedByCostedNetwork.</param>
/// <param name="Percent">Progress, 0 to 100, when the size is known.</param>
/// <param name="BytesTransferred">Bytes transferred so far.</param>
/// <param name="BytesToTransfer">Total bytes, when known.</param>
/// <param name="BytesPerSecond">For <c>progress</c>: the speed Shiny reported, or one the plugin worked out from successive updates.</param>
/// <param name="StatusCode">For <c>failed</c>: the HTTP status code, when the failure was an HTTP response.</param>
/// <param name="Error">For <c>failed</c>: the exception.</param>
/// <param name="Count">For <c>cleared</c>: how many transfers the plugin was following.</param>
/// <param name="Test">True for transfers the <c>queue_test</c> tool queued.</param>
public sealed record TransferEvent(
    string Kind,
    string? Id,
    string? Uri,
    string? Method,
    string? Direction,
    TransferType? Type,
    HttpTransferState? Status,
    double? Percent,
    long? BytesTransferred,
    long? BytesToTransfer,
    long? BytesPerSecond,
    int? StatusCode,
    string? Error,
    int? Count,
    bool Test);
