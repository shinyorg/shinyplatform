using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.Data.Sync.Infrastructure;
using Shiny.Extensions.Stores.Repositories;
using Shiny.MauiDevFlow;

namespace Shiny.Data.Sync.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.Data.Sync. Registered by
/// <see cref="DataSyncDevFlowServiceCollectionExtensions.AddShinyDataSyncDevFlow"/>.
/// </summary>
public sealed class DataSyncDevFlowExtension(DataSyncDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.Data.Sync: the outbox of pending operations with attempts and errors, each endpoint's last pull, pulls, cancels on demand, and a live feed of sync activity: queued, sent, retried, failed, conflicts, pulls and received items.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.sync";

    const string Category = "sync";

    /// <summary>Said by the status tool, so an agent knows what the feed can miss.</summary>
    internal const string Note =
        "The events feed and totals start when the DevFlow agent starts the plugin; sync that ran earlier (an Apple background launch, a pull at app start) is not in them, but lastPulledAt per endpoint comes from Shiny's own cursor store. A conflict's resolution is inferred from the engine's next event, and the remote payload of a conflict is not visible. CancelAll<T> for one entity type removes operations without an event.";

    static readonly MethodInfo PullNowMethod = typeof(IDataSyncManager).GetMethod(nameof(IDataSyncManager.PullNow))!;

    IDataSyncManager? manager;
    IRepository? repository;
    string? monitorError;

    /// <summary>Tools are published to MCP as <c>ext_sync_*</c>.</summary>
    public override string? ToolPrefix => "sync";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Whether a sync manager is registered and which, outbox size by state, each registered endpoint (URL, direction, batching, retry and conflict policy) with its last pull (time and cursor from Shiny's store; items and error when the plugin saw it), totals of sent, failed, conflicts, retries, pulls and received items since the plugin started, and the last error.",
            "GET",
            "/status",
            async _ => DevFlowResponse.Json(await GetStatusAsync().ConfigureAwait(false)),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "pending",
            "The outbox: operations waiting to be sent or being retried, oldest first, with endpoint, verb, entity id, state, attempts, last error, when the next attempt is allowed, and the payload. Use the id with cancel.",
            "GET",
            "/pending",
            async request =>
            {
                if (Manager is not { } current)
                    return NotRegistered();
                var endpoint = request.GetString("endpoint");
                var state = request.GetString("state");
                var list = await GetPendingAsync(current).ConfigureAwait(false);
                return DevFlowResponse.Json(list
                    .Where(o => endpoint is null || o.EndpointKey.Matches(endpoint))
                    .Where(o => state is null || o.State.ToString().Equals(state, StringComparison.OrdinalIgnoreCase)));
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "endpoint": { "type": "string", "description": "Only operations whose endpoint (entity type name) contains this text." },
                    "state": { "type": "string", "enum": ["pending", "inProgress", "error", "conflictPending"], "description": "Only operations in this state." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "pull_all",
            "Pulls server changes now, and returns each pull's outcome (items dispatched to the app's OnReceived, cursor, error) and the endpoints that were skipped. The app's delegates receive the items and the cursors move, as for any pull. Without endpoint it calls PullAll, which skips push-only endpoints, endpoints whose MinPullInterval is null (manual only) or not yet elapsed, and pulls already running. With endpoint it calls PullNow for that entity type, which ignores MinPullInterval.",
            "POST",
            "/pull-all",
            PullAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "endpoint": { "type": "string", "description": "Pull only this endpoint: its key (the entity type's full name) or the type's short name." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "cancel",
            "Cancels one outbox operation and removes it, so the change it carries is never sent. The app's delegates are not called. Returns the operation as it was.",
            "POST",
            "/cancel",
            CancelAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "id": { "type": "string", "description": "The operation id, from the pending tool or an outbox event." }
                  },
                  "required": ["id"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "cancel_all",
            "Cancels every outbox operation, so none of the local changes waiting to be sent will be. Returns how many there were.",
            "POST",
            "/cancel-all",
            CancelAllAsync,
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's event feed, totals and remembered pulls. The outbox and Shiny's cursors are not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "events",
            "Sync activity as it happens, one event per Shiny SyncEvent: outbox operations queued, started, sent, retried (with the next attempt time), failed and conflicting (with the HTTP status and, after a conflict, how it was resolved); pulls started, completed with item count and cursor, or failed; each received item; tombstones; and outboxCleared when CancelAll runs.",
            recorder.Events,
            ["kind", "endpoint", "verb", "entityId", "statusCode", "itemCount", "error"]);
    }

    /// <summary>Follows the manager's activity and the outbox store.</summary>
    protected override Task StartAsync(IDevFlowExtensionContext context, CancellationToken cancellationToken)
    {
        try
        {
            manager = services.GetService<IDataSyncManager>();
            if (manager is not null)
                manager.Activity += OnActivity;

            repository = services.GetService<IRepository>();
            if (repository is not null)
                repository.ActionOccurred += OnRepositoryAction;
        }
        catch (Exception ex)
        {
            monitorError = Describe.Error(ex);
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override Task StopAsync(CancellationToken cancellationToken)
    {
        if (manager is not null)
            manager.Activity -= OnActivity;
        if (repository is not null)
            repository.ActionOccurred -= OnRepositoryAction;
        manager = null;
        repository = null;
        return Task.CompletedTask;
    }

    void OnActivity(object? sender, SyncEvent e) => recorder.OnActivity(e);

    void OnRepositoryAction(object? sender, (RepositoryAction Action, Type EntityType, IRepositoryEntity? Entity) e)
        => recorder.OnRepositoryAction(e.Action, e.EntityType);

    IDataSyncManager? Manager
    {
        get
        {
            try
            {
                return manager ?? services.GetService<IDataSyncManager>();
            }
            catch
            {
                return null;
            }
        }
    }

    T? TryGet<T>(List<string> errors, string what) where T : class
    {
        try
        {
            return services.GetService<T>();
        }
        catch (Exception ex)
        {
            errors.Add($"{what}: {Describe.Error(ex)}");
            return null;
        }
    }

    internal async Task<DataSyncStatus> GetStatusAsync()
    {
        var current = Manager;
        var errors = new List<string>();
        if (monitorError is not null)
            errors.Add($"monitoring: {monitorError}");

        IReadOnlyList<PendingOperation> pending = [];
        if (current is not null)
        {
            try
            {
                pending = await GetPendingAsync(current).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                errors.Add($"pending: {Describe.Error(ex)}");
            }
        }

        var store = repository ?? TryGet<IRepository>(errors, "store");
        var endpoints = (TryGet<SyncEndpointRegistry>(errors, "endpoints")?.All ?? [])
            .Select(e =>
            {
                SyncCursor? cursor = null;
                try
                {
                    cursor = store?.Get<SyncCursor>(e.Key);
                }
                catch (Exception ex)
                {
                    errors.Add($"cursor {e.Key}: {Describe.Error(ex)}");
                }
                return new EndpointInfo(
                    e.Key,
                    DataSyncDevFlowRecorder.Short(e.Key),
                    e.Url,
                    e.PullUrl,
                    e.Direction,
                    e.Batch,
                    e.UseMeteredConnection,
                    e.MaxAttempts,
                    e.DefaultConflictPolicy,
                    e.MinPullInterval,
                    pending.Count(p => p.EndpointKey == e.Key),
                    cursor?.LastPulledAt,
                    cursor?.Cursor,
                    recorder.GetLastPull(e.Key));
            })
            .OrderBy(e => e.Key, StringComparer.Ordinal)
            .ToList();

        return new DataSyncStatus(
            current is not null,
            current is null ? null : Describe.TypeName(current.GetType()),
            manager is not null,
            pending.Count,
            pending.GroupBy(p => p.State).ToDictionary(g => JsonNamingPolicy.CamelCase.ConvertName(g.Key.ToString()), g => g.Count()),
            endpoints,
            recorder.LastPull,
            recorder.Totals,
            AppDelegates(errors),
            recorder.Events.LastSequence,
            Note,
            errors);
    }

    async Task<IReadOnlyList<PendingOperation>> GetPendingAsync(IDataSyncManager current)
    {
        var list = await current.GetPending().ConfigureAwait(false);
        return list
            .OrderBy(o => o.CreatedAt)
            .Select(o => new PendingOperation(
                o.Identifier,
                o.EndpointKey,
                DataSyncDevFlowRecorder.Short(o.EndpointKey),
                o.EntityIdentifier,
                o.Verb,
                o.State,
                o.Attempts,
                o.LastError,
                o.CreatedAt,
                o.NextAttemptAt,
                recorder.Payload(o.Payload)))
            .ToList();
    }

    IReadOnlyList<string> AppDelegates(List<string> errors)
    {
        try
        {
            return services.GetServices<IDataSyncDelegate>().Select(d => Describe.TypeName(d.GetType())).ToList();
        }
        catch (Exception ex)
        {
            errors.Add($"delegates: {Describe.Error(ex)}");
            return [];
        }
    }

    async Task<DevFlowResponse> PullAsync(DevFlowRequest request)
    {
        if (Manager is not { } current)
            return NotRegistered();

        var all = services.GetService<SyncEndpointRegistry>()?.All.ToList() ?? [];
        var name = request.GetString("endpoint");
        SyncEndpoint? target = null;
        if (name is not null)
        {
            var matches = all.Where(e => string.Equals(e.Key, name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
                matches = all.Where(e => string.Equals(DataSyncDevFlowRecorder.Short(e.Key), name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
                return DevFlowResponse.Error($"No endpoint matches '{name}'. Registered: {string.Join(", ", all.Select(e => e.Key))}", 404);
            if (matches.Count > 1)
                return DevFlowResponse.Error($"'{name}' matches several endpoints; pass the full key: {string.Join(", ", matches.Select(e => e.Key))}", 409);
            target = matches[0];
            if (target.Direction == SyncDirection.PushOnly)
                return DevFlowResponse.Error($"Endpoint '{target.Key}' is push-only; it has nothing to pull.", 409);
        }

        var since = recorder.Events.LastSequence;
        try
        {
            if (target is null)
                await current.PullAll(request.CancellationToken).ConfigureAwait(false);
            else
                await ((Task)PullNowMethod.MakeGenericMethod(target.EntityType).Invoke(current, [request.CancellationToken])!).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            var error = ex is TargetInvocationException { InnerException: { } inner } ? inner : ex;
            return DevFlowResponse.Error($"Pull failed: {Describe.Error(error)}", 500);
        }

        // Shiny raises the pull's events before the call returns; read back the ones this call produced.
        var pulled = recorder.Events.Read(since, 1000).Events
            .Select(e => e.Data)
            .Where(d => d.GetProperty("kind").GetString() is "inboxPullCompleted" or "inboxPullFailed")
            .Select(d => new PullOutcome(
                d.GetProperty("endpointKey").GetString()!,
                d.GetProperty("kind").GetString() == "inboxPullCompleted",
                d.TryGetProperty("itemCount", out var items) && items.ValueKind == JsonValueKind.Number ? items.GetInt32() : null,
                d.TryGetProperty("cursor", out var cursor) && cursor.ValueKind == JsonValueKind.String ? cursor.GetString() : null,
                d.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String ? err.GetString() : null))
            .ToList();

        var expected = target is null ? all : [target];
        var skipped = expected
            .Where(e => pulled.All(p => p.EndpointKey != e.Key))
            .Select(e => new SkippedPull(e.Key, e.Direction == SyncDirection.PushOnly
                ? "push-only"
                : e.MinPullInterval is null
                    ? "MinPullInterval is null (manual only): pass endpoint to pull it"
                    : "throttled by MinPullInterval, or a pull was already running"))
            .ToList();

        return DevFlowResponse.Json(new PullResult(
            target is null ? "PullAll" : "PullNow",
            pulled,
            skipped,
            manager is null ? "The plugin is not following the manager's events, so outcomes are unknown." : null));
    }

    async Task<DevFlowResponse> CancelAsync(DevFlowRequest request)
    {
        if (Manager is not { } current)
            return NotRegistered();

        var id = request.GetString("id");
        if (id is null)
            return DevFlowResponse.Error("Pass the operation id in 'id'. The pending tool lists them.");

        var operation = (await GetPendingAsync(current).ConfigureAwait(false)).FirstOrDefault(o => o.Id == id);
        if (operation is null)
            return DevFlowResponse.Error($"No pending operation with id '{id}'. It may have been sent already.", 404);

        try
        {
            await current.Cancel(id).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"Cancel failed: {Describe.Error(ex)}", 500);
        }
        return DevFlowResponse.Json(operation);
    }

    async Task<DevFlowResponse> CancelAllAsync(DevFlowRequest request)
    {
        if (Manager is not { } current)
            return NotRegistered();

        var count = (await current.GetPending().ConfigureAwait(false)).Count;
        try
        {
            await current.CancelAll().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"CancelAll failed: {Describe.Error(ex)}", 500);
        }
        var remaining = (await current.GetPending().ConfigureAwait(false)).Count;
        return DevFlowResponse.Json(new CancelAllResult(count, remaining));
    }

    static DevFlowResponse NotRegistered()
        => DevFlowResponse.Error("No IDataSyncManager is registered in the app. Call services.AddDataSync<TDelegate>(...).", 409);
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="ManagerRegistered">True when the app registered an <see cref="IDataSyncManager"/>.</param>
/// <param name="Manager">The sync manager's type.</param>
/// <param name="Monitoring">True while the plugin follows the manager's Activity events.</param>
/// <param name="Pending">Operations in the outbox.</param>
/// <param name="PendingByState">Those operations counted by state.</param>
/// <param name="Endpoints">The registered endpoints.</param>
/// <param name="LastPull">The most recent pull the plugin saw, of any endpoint.</param>
/// <param name="Totals">Totals since the plugin started or was cleared.</param>
/// <param name="AppDelegates">The app's sync delegates.</param>
/// <param name="EventsPublished">Sequence number of the last event.</param>
/// <param name="Note">What the plugin can and can't see.</param>
/// <param name="Errors">Anything that could not be read.</param>
public sealed record DataSyncStatus(
    bool ManagerRegistered,
    string? Manager,
    bool Monitoring,
    int Pending,
    IReadOnlyDictionary<string, int> PendingByState,
    IReadOnlyList<EndpointInfo> Endpoints,
    PullInfo? LastPull,
    SyncTotals Totals,
    IReadOnlyList<string> AppDelegates,
    long EventsPublished,
    string Note,
    IReadOnlyList<string> Errors);

/// <summary>A registered sync endpoint, from the <c>status</c> tool.</summary>
/// <param name="Key">The endpoint key (the entity type's full name).</param>
/// <param name="Name">The entity type's short name.</param>
/// <param name="Url">Where operations are sent.</param>
/// <param name="PullUrl">Where pulls go, when different.</param>
/// <param name="Direction">Both, PullOnly or PushOnly.</param>
/// <param name="Batch">Whether operations are sent in batches.</param>
/// <param name="UseMeteredConnection">Whether sync may use a metered network.</param>
/// <param name="MaxAttempts">Send attempts before an operation fails.</param>
/// <param name="ConflictPolicy">How conflicts are resolved: AskDelegate, ServerWins or ClientWins.</param>
/// <param name="MinPullInterval">Least time between automatic pulls; null means pulls happen only on request.</param>
/// <param name="Pending">Outbox operations for this endpoint.</param>
/// <param name="LastPulledAt">When the last pull finished, from Shiny's cursor store (also set by a failed pull).</param>
/// <param name="Cursor">The stored pull cursor.</param>
/// <param name="LastPull">The last pull the plugin saw, with item count and error.</param>
public sealed record EndpointInfo(
    string Key,
    string Name,
    string Url,
    string? PullUrl,
    SyncDirection Direction,
    bool Batch,
    bool UseMeteredConnection,
    int MaxAttempts,
    ConflictPolicy ConflictPolicy,
    TimeSpan? MinPullInterval,
    int Pending,
    DateTimeOffset? LastPulledAt,
    string? Cursor,
    PullInfo? LastPull);

/// <summary>An outbox operation, from the <c>pending</c> and <c>cancel</c> tools.</summary>
/// <param name="Id">The operation id.</param>
/// <param name="EndpointKey">The endpoint key.</param>
/// <param name="Endpoint">The entity type's short name.</param>
/// <param name="EntityId">The entity's identifier.</param>
/// <param name="Verb">Create, Update or Delete.</param>
/// <param name="State">Pending, InProgress, Error or ConflictPending.</param>
/// <param name="Attempts">Send attempts so far.</param>
/// <param name="LastError">The last attempt's error.</param>
/// <param name="CreatedAt">When it was queued.</param>
/// <param name="NextAttemptAt">When the next attempt is allowed; null means now.</param>
/// <param name="Payload">The JSON sent, when capture is on.</param>
public sealed record PendingOperation(
    string Id,
    string EndpointKey,
    string Endpoint,
    string EntityId,
    SyncVerb Verb,
    SyncOperationState State,
    int Attempts,
    string? LastError,
    DateTimeOffset CreatedAt,
    DateTimeOffset? NextAttemptAt,
    string? Payload);

/// <summary>Result of the <c>pull_all</c> tool.</summary>
/// <param name="Call">The manager method called: PullAll or PullNow.</param>
/// <param name="Pulled">Each pull that ran.</param>
/// <param name="Skipped">Endpoints that were not pulled, and the likely reason.</param>
/// <param name="Note">Set when outcomes could not be observed.</param>
public sealed record PullResult(string Call, IReadOnlyList<PullOutcome> Pulled, IReadOnlyList<SkippedPull> Skipped, string? Note);

/// <summary>One pull that ran.</summary>
public sealed record PullOutcome(string EndpointKey, bool Succeeded, int? ItemCount, string? Cursor, string? Error);

/// <summary>An endpoint a pull did not reach.</summary>
public sealed record SkippedPull(string EndpointKey, string Reason);

/// <summary>Result of the <c>cancel_all</c> tool.</summary>
/// <param name="Canceled">How many operations the outbox held before.</param>
/// <param name="Remaining">How many it holds after.</param>
public sealed record CancelAllResult(int Canceled, int Remaining);
