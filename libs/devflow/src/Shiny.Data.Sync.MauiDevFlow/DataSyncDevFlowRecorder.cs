using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.Extensions.Stores.Repositories;
using Shiny.MauiDevFlow;

namespace Shiny.Data.Sync.MauiDevFlow;

/// <summary>
/// Records the sync engine's activity, from the manager's <see cref="IDataSyncManager.Activity"/> stream
/// and the outbox store. A singleton from app startup that owns the event feed and the totals; it is fed
/// once the DevFlow agent starts the plugin.
/// </summary>
/// <remarks>
/// The plugin registers no extra <see cref="IDataSyncDelegate"/>: Shiny asks only the first delegate that
/// answers <c>OnConflict</c>, so an extra delegate could decide the app's conflicts. Every entry point
/// swallows its own failures: a recorder problem never reaches Shiny or the app.
/// </remarks>
public sealed class DataSyncDevFlowRecorder
{
    readonly ConcurrentDictionary<string, PullInfo> lastPulls = new(StringComparer.Ordinal);
    readonly ConcurrentDictionary<string, int> conflicted = new(StringComparer.Ordinal);
    readonly object gate = new();
    int sent;
    int failed;
    int conflicts;
    int retries;
    int pulls;
    int pullFailures;
    int itemsReceived;
    string? lastError;
    DateTimeOffset? lastErrorAt;

    internal DataSyncDevFlowRecorder(DataSyncDevFlowOptions options)
    {
        Options = options;
        Events = new DevFlowEventStream<SyncActivityEvent>(options.Capacity);
    }

    internal DataSyncDevFlowOptions Options { get; }

    /// <summary>Every outbox and inbox moment, oldest first.</summary>
    public DevFlowEventStream<SyncActivityEvent> Events { get; }

    internal SyncTotals Totals
    {
        get
        {
            lock (gate)
                return new SyncTotals(sent, failed, conflicts, retries, pulls, pullFailures, itemsReceived, lastError, lastErrorAt);
        }
    }

    internal PullInfo? GetLastPull(string endpointKey) => lastPulls.TryGetValue(endpointKey, out var pull) ? pull : null;

    internal PullInfo? LastPull => lastPulls.Values.OrderByDescending(p => p.At).FirstOrDefault();

    internal void OnActivity(SyncEvent e)
    {
        try
        {
            var op = e.Operation;
            string? resolution = null;
            lock (gate)
            {
                switch (e.Type)
                {
                    case SyncEventType.OutboxSent:
                        // After a conflict, Shiny reports AcceptRemote as a sent operation with the 409/412.
                        if (op is not null && conflicted.TryRemove(op.Identifier, out _))
                            resolution = "acceptRemote: the local change was dropped and the server copy delivered to OnReceived";
                        else
                            sent++;
                        break;
                    case SyncEventType.OutboxFailed:
                        failed++;
                        if (op is not null)
                            conflicted.TryRemove(op.Identifier, out _);
                        SetError($"{Short(e.EndpointKey)} {op?.Verb} {op?.EntityIdentifier}", e.StatusCode, e.Error);
                        break;
                    case SyncEventType.OutboxConflict:
                        conflicts++;
                        if (op is not null)
                            conflicted[op.Identifier] = e.StatusCode ?? 0;
                        break;
                    case SyncEventType.OutboxRetryScheduled:
                        if (op is not null && e.Error is null && conflicted.TryRemove(op.Identifier, out _))
                            resolution = "retryLocal: keepLocal or a merged payload, sent again";
                        else
                            retries++;
                        break;
                    case SyncEventType.OutboxCanceled:
                        if (op is not null)
                            conflicted.TryRemove(op.Identifier, out _);
                        break;
                    case SyncEventType.InboxPullCompleted:
                        pulls++;
                        break;
                    case SyncEventType.InboxPullFailed:
                        pullFailures++;
                        SetError($"pull {Short(e.EndpointKey)}", e.StatusCode, e.Error);
                        break;
                    case SyncEventType.InboxItemReceived:
                        itemsReceived++;
                        break;
                }
            }

            if (e.Type is SyncEventType.InboxPullCompleted or SyncEventType.InboxPullFailed)
                lastPulls[e.EndpointKey] = new PullInfo(e.EndpointKey, DateTimeOffset.UtcNow, e.Type == SyncEventType.InboxPullCompleted, e.ItemCount, e.Cursor, Describe.Error(e.Error));

            var item = e.Item;
            Events.Publish(new SyncActivityEvent(
                JsonNamingPolicy.CamelCase.ConvertName(e.Type.ToString()),
                e.EndpointKey,
                Short(e.EndpointKey),
                op?.Identifier,
                op?.EntityIdentifier,
                op?.Verb ?? item?.Verb,
                op?.State,
                op?.Attempts,
                op?.NextAttemptAt,
                e.StatusCode,
                e.ItemCount,
                e.Cursor,
                Describe.Error(e.Error),
                resolution,
                Payload(op?.Payload ?? item?.RawPayload)));
        }
        catch
        {
            // Never let the recorder fail the sync engine's event.
        }
    }

    internal void OnRepositoryAction(RepositoryAction action, Type entityType)
    {
        try
        {
            // CancelAll clears the outbox without an Activity event of its own.
            if (action == RepositoryAction.Clear && entityType == typeof(SyncOperation))
            {
                conflicted.Clear();
                Events.Publish(new SyncActivityEvent("outboxCleared", null, null, null, null, null, null, null, null, null, null, null, null, null, null));
            }
        }
        catch
        {
        }
    }

    internal string? Payload(string? json)
    {
        if (!Options.CapturePayloads || json is null)
            return null;
        return json.Length <= Options.MaxPayloadLength ? json : json[..Options.MaxPayloadLength] + "…";
    }

    internal void Clear()
    {
        lock (gate)
        {
            sent = failed = conflicts = retries = pulls = pullFailures = itemsReceived = 0;
            lastError = null;
            lastErrorAt = null;
        }
        lastPulls.Clear();
        Events.Clear();
    }

    /// <summary>The endpoint key is the entity type's full name; the short name reads better.</summary>
    internal static string Short(string key)
    {
        var dot = key.LastIndexOf('.');
        var plus = key.LastIndexOf('+');
        var cut = Math.Max(dot, plus);
        return cut >= 0 && cut < key.Length - 1 ? key[(cut + 1)..] : key;
    }

    void SetError(string what, int? statusCode, Exception? exception)
    {
        lastError = $"{what}: {(statusCode is > 0 ? $"HTTP {statusCode} " : "")}{Describe.Error(exception) ?? "(no exception)"}";
        lastErrorAt = DateTimeOffset.UtcNow;
    }
}

/// <summary>One entry in the <c>events</c> stream: a <see cref="SyncEvent"/> from the sync engine.</summary>
/// <param name="Kind">
/// The Shiny <see cref="SyncEventType"/>, camel-cased: <c>outboxQueued</c>, <c>outboxStarted</c>, <c>outboxSent</c>,
/// <c>outboxFailed</c>, <c>outboxConflict</c>, <c>outboxRetryScheduled</c>, <c>outboxCanceled</c>, <c>inboxPullStarted</c>,
/// <c>inboxItemReceived</c>, <c>inboxPullCompleted</c>, <c>inboxPullFailed</c>, <c>tombstonesApplied</c>; and
/// <c>outboxCleared</c> when CancelAll empties the outbox.
/// </param>
/// <param name="EndpointKey">The endpoint key (the entity type's full name).</param>
/// <param name="Endpoint">The entity type's short name.</param>
/// <param name="OperationId">For outbox events, the operation id, which <c>cancel</c> accepts.</param>
/// <param name="EntityId">For outbox events, the entity's identifier.</param>
/// <param name="Verb">Create, Update or Delete.</param>
/// <param name="State">For outbox events, the operation's state.</param>
/// <param name="Attempts">For outbox events, send attempts so far.</param>
/// <param name="NextAttemptAt">For <c>outboxRetryScheduled</c>, when it will be tried again.</param>
/// <param name="StatusCode">The HTTP status code, when there was one.</param>
/// <param name="ItemCount">For pulls and tombstones, how many items were dispatched.</param>
/// <param name="Cursor">For pulls, the cursor recorded.</param>
/// <param name="Error">The exception, for failures and retries.</param>
/// <param name="Resolution">After an <c>outboxConflict</c>, how it was resolved, as far as the engine's events show.</param>
/// <param name="Payload">The operation payload, or the received item's raw JSON, when capture is on.</param>
public sealed record SyncActivityEvent(
    string Kind,
    string? EndpointKey,
    string? Endpoint,
    string? OperationId,
    string? EntityId,
    SyncVerb? Verb,
    SyncOperationState? State,
    int? Attempts,
    DateTimeOffset? NextAttemptAt,
    int? StatusCode,
    int? ItemCount,
    string? Cursor,
    string? Error,
    string? Resolution,
    string? Payload);

/// <summary>The last pull of one endpoint the plugin saw.</summary>
/// <param name="EndpointKey">The endpoint key.</param>
/// <param name="At">When it finished.</param>
/// <param name="Succeeded">False when the pull failed.</param>
/// <param name="ItemCount">Items dispatched.</param>
/// <param name="Cursor">The cursor recorded.</param>
/// <param name="Error">Why it failed.</param>
public sealed record PullInfo(string EndpointKey, DateTimeOffset At, bool Succeeded, int? ItemCount, string? Cursor, string? Error);

/// <summary>Totals since the plugin started or was cleared.</summary>
public sealed record SyncTotals(
    int Sent,
    int Failed,
    int Conflicts,
    int RetriesScheduled,
    int Pulls,
    int PullFailures,
    int ItemsReceived,
    string? LastError,
    DateTimeOffset? LastErrorAt);
