using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.Extensions.Stores.Repositories;
using Shiny.MauiDevFlow;

namespace Shiny.Net.Http.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.Net.Http. Registered by
/// <see cref="HttpTransfersDevFlowServiceCollectionExtensions.AddShinyHttpTransfersDevFlow"/>.
/// </summary>
public sealed class HttpTransfersDevFlowExtension(HttpTransfersDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.Net.Http: the app's background uploads and downloads with status, progress and speed; cancel, pause and resume; a test download; and a feed of transfers queued, progressing, paused, completed and failed.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.transfers";

    const string Category = "transfers";

    /// <summary>Said by the status tool, so an agent knows what the feed can miss.</summary>
    internal const string Note =
        "Completed and failed transfers are recorded from app start. Queued, progress, pause, resume and cancel events are recorded only while the DevFlow agent runs, because they come from manager and store events the plugin subscribes to when it starts. Transfers that finished before the app started (iOS hands them back on relaunch) appear only if Shiny calls the delegates in this process.";

    IHttpTransferManager? manager;
    IRepository? repository;
    string? monitorError;

    /// <summary>Tools are published to MCP as <c>ext_transfers_*</c>.</summary>
    public override string? ToolPrefix => "transfers";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Whether a transfer manager is registered and which, how many transfers it holds by state, how many completed, failed and were cancelled since the app started (or the last clear), the last error, the app's transfer delegates, and what the plugin can and can't see.",
            "GET",
            "/status",
            async _ => DevFlowResponse.Json(await GetStatusAsync().ConfigureAwait(false)),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "transfers",
            "The transfers the manager holds now (queued, running or paused; finished ones are removed by Shiny, so read the events stream for those): id, URI, method, upload or download, state, percent, bytes, speed in bytes per second when known, created time and the local file. Use the id with cancel, pause and resume.",
            "GET",
            "/transfers",
            async request =>
            {
                if (Manager is null)
                    return NotRegistered();
                var status = request.GetString("status");
                var contains = request.GetString("contains");
                var list = await GetTransfersAsync().ConfigureAwait(false);
                return DevFlowResponse.Json(list
                    .Where(t => status is null || t.Status.ToString().Equals(status, StringComparison.OrdinalIgnoreCase))
                    .Where(t => contains is null || t.Id.Matches(contains) || t.Uri.Matches(contains)));
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "status": { "type": "string", "enum": ["pending", "paused", "pausedByNoNetwork", "pausedByCostedNetwork", "inProgress"], "description": "Only transfers in this state." },
                    "contains": { "type": "string", "description": "Only transfers whose id or URI contains this text." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "cancel",
            "Cancels one transfer through the manager and removes it; a partial download file is deleted. The app's delegates are not called for a cancel. Returns the state before and whether it is gone.",
            "POST",
            "/cancel",
            request => ActOnAsync(request, "cancel", (m, id) => m.Cancel(id)),
            parameters: IdSchema("The transfer to cancel."),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "pause",
            "Pauses a queued or running transfer without removing it. Downloads continue where they stopped when resumed; uploads start again from the beginning. Shiny ignores a transfer that is already finished or paused, and the result says whether the state changed.",
            "POST",
            "/pause",
            request => ActOnAsync(request, "pause", (m, id) => m.Pause(id)),
            parameters: IdSchema("The transfer to pause."),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "resume",
            "Resumes a paused transfer (Paused, PausedByNoNetwork or PausedByCostedNetwork). Shiny ignores a transfer that isn't paused, and the result says whether the state changed. The managed HttpClient manager picks it up on its next pass, which can take up to its poll interval.",
            "POST",
            "/resume",
            request => ActOnAsync(request, "resume", (m, id) => m.Resume(id)),
            parameters: IdSchema("The transfer to resume."),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "cancel_all",
            "Cancels every transfer the manager holds, the app's own included, and deletes partial downloads. Returns how many there were.",
            "POST",
            "/cancel-all",
            CancelAllAsync,
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "queue_test",
            "Queues a real background download of the given http or https URL through the app's transfer manager, into a file in the app's temp folder, and returns the new transfer (its id starts with devflow-test-). Use a small file. It behaves as any app transfer does: the app's own IHttpTransferDelegate.OnCompleted or OnError is called for it, so app code that reacts to finished downloads runs too, and it shows in the app's transfer lists. Follow it with the events stream or the transfers tool.",
            "POST",
            "/queue-test",
            QueueTestAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "url": { "type": "string", "description": "The http or https URL to download." },
                    "fileName": { "type": "string", "description": "File name in the temp folder. Defaults to the transfer id." },
                    "useMeteredConnection": { "type": "boolean", "description": "Allow cellular or other metered networks. Defaults to true." }
                  },
                  "required": ["url"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's event feed and its completed, failed and cancelled totals. Transfers are not affected.",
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
            "Transfers as they change: queued, progress (on each 10% step, at 100%, or at most every second, with speed), paused (with why: Paused, PausedByNoNetwork, PausedByCostedNetwork), resumed, canceled, completed, failed with the HTTP status code and error, and cleared when CancelAll removes everything.",
            recorder.Events,
            ["kind", "id", "direction", "status", "percent", "bytesPerSecond", "statusCode", "error"]);
    }

    /// <summary>Follows the manager's updates and the transfer store.</summary>
    protected override Task StartAsync(IDevFlowExtensionContext context, CancellationToken cancellationToken)
    {
        try
        {
            manager = services.GetService<IHttpTransferManager>();
            if (manager is not null)
                manager.UpdateReceived += OnUpdateReceived;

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
            manager.UpdateReceived -= OnUpdateReceived;
        if (repository is not null)
            repository.ActionOccurred -= OnRepositoryAction;
        manager = null;
        repository = null;
        return Task.CompletedTask;
    }

    void OnUpdateReceived(object? sender, HttpTransferResult result) => recorder.OnUpdate(result);

    void OnRepositoryAction(object? sender, (RepositoryAction Action, Type EntityType, IRepositoryEntity? Entity) e)
        => recorder.OnRepositoryAction(e.Action, e.EntityType, e.Entity);

    IHttpTransferManager? Manager
    {
        get
        {
            try
            {
                return manager ?? services.GetService<IHttpTransferManager>();
            }
            catch
            {
                return null;
            }
        }
    }

    internal async Task<HttpTransfersStatus> GetStatusAsync()
    {
        var current = Manager;
        var errors = new List<string>();
        if (monitorError is not null)
            errors.Add($"monitoring: {monitorError}");

        IReadOnlyList<TransferInfo> transfers = [];
        if (current is not null)
        {
            try
            {
                transfers = await GetTransfersAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                errors.Add($"transfers: {Describe.Error(ex)}");
            }
        }

        var (lastError, lastErrorAt) = recorder.LastError;
        return new HttpTransfersStatus(
            current is not null,
            current is null ? null : Describe.TypeName(current.GetType()),
            manager is not null && repository is not null,
            transfers.Count,
            transfers.GroupBy(t => t.Status).ToDictionary(g => JsonNamingPolicy.CamelCase.ConvertName(g.Key.ToString()), g => g.Count()),
            recorder.CompletedCount,
            recorder.FailedCount,
            recorder.CanceledCount,
            lastError,
            lastErrorAt,
            AppDelegates(),
            recorder.Events.LastSequence,
            Note,
            errors);
    }

    async Task<IReadOnlyList<TransferInfo>> GetTransfersAsync()
    {
        var list = await Manager!.GetTransfers().ConfigureAwait(false);
        return list
            .Select(t =>
            {
                var (speed, speedAt) = recorder.GetSpeed(t.Identifier);
                return new TransferInfo(
                    t.Identifier,
                    t.Request.Uri,
                    HttpTransfersDevFlowRecorder.Method(t.Request),
                    HttpTransfersDevFlowRecorder.Direction(t.Request.Type),
                    t.Request.Type,
                    t.Status,
                    HttpTransfersDevFlowRecorder.Percent(t.BytesTransferred, t.BytesToTransfer),
                    t.BytesTransferred,
                    t.BytesToTransfer,
                    t.Status == HttpTransferState.InProgress ? speed : null,
                    speedAt,
                    t.CreatedAt,
                    t.Request.UseMeteredConnection,
                    t.Request.LocalFilePath,
                    HttpTransfersDevFlowRecorder.IsTest(t.Identifier));
            })
            .OrderBy(t => t.CreatedAt)
            .ToList();
    }

    IReadOnlyList<string> AppDelegates()
    {
        try
        {
            return services.GetServices<IHttpTransferDelegate>()
                .Where(d => d is not DevFlowHttpTransferDelegate)
                .Select(d => Describe.TypeName(d.GetType()))
                .ToList();
        }
        catch (Exception ex)
        {
            return [$"<{Describe.Error(ex)}>"];
        }
    }

    async Task<DevFlowResponse> ActOnAsync(DevFlowRequest request, string action, Func<IHttpTransferManager, string, Task> act)
    {
        if (Manager is not { } current)
            return NotRegistered();

        var id = request.GetString("id");
        if (id is null)
            return DevFlowResponse.Error("Pass the transfer id in 'id'. The transfers tool lists them.");

        var before = (await current.GetTransfers().ConfigureAwait(false)).FirstOrDefault(t => t.Identifier == id);
        if (before is null)
            return DevFlowResponse.Error($"No transfer with id '{id}'. It may have finished; the transfers tool lists the ones the manager holds.", 404);

        try
        {
            await act(current, id).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"{action} failed: {Describe.Error(ex)}", 500);
        }

        var after = (await current.GetTransfers().ConfigureAwait(false)).FirstOrDefault(t => t.Identifier == id);
        return DevFlowResponse.Json(new TransferActionResult(
            id,
            action,
            before.Status,
            after?.Status,
            after is null,
            after is null || after.Status != before.Status));
    }

    async Task<DevFlowResponse> CancelAllAsync(DevFlowRequest request)
    {
        if (Manager is not { } current)
            return NotRegistered();

        var count = (await current.GetTransfers().ConfigureAwait(false)).Count;
        try
        {
            await current.CancelAll().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"CancelAll failed: {Describe.Error(ex)}", 500);
        }
        var remaining = (await current.GetTransfers().ConfigureAwait(false)).Count;
        return DevFlowResponse.Json(new CancelAllResult(count, remaining));
    }

    async Task<DevFlowResponse> QueueTestAsync(DevFlowRequest request)
    {
        if (Manager is not { } current)
            return NotRegistered();

        var url = request.GetString("url");
        if (url is null || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return DevFlowResponse.Error("Pass an absolute http or https URL in 'url'.");

        var id = HttpTransfersDevFlowRecorder.TestPrefix + Guid.NewGuid().ToString("N");
        var fileName = request.GetString("fileName") ?? id;
        if (fileName != Path.GetFileName(fileName))
            return DevFlowResponse.Error("'fileName' must be a file name, not a path.");

        var directory = Path.Combine(Path.GetTempPath(), "shiny-devflow-transfers");
        var path = Path.Combine(directory, fileName);
        try
        {
            Directory.CreateDirectory(directory);
            var transfer = await current.Queue(new HttpTransferRequest(
                id,
                uri.ToString(),
                TransferType.Download,
                path,
                request.GetBool("useMeteredConnection", defaultValue: true))).ConfigureAwait(false);

            return DevFlowResponse.Json(new TransferInfo(
                transfer.Identifier,
                transfer.Request.Uri,
                HttpTransfersDevFlowRecorder.Method(transfer.Request),
                "download",
                transfer.Request.Type,
                transfer.Status,
                HttpTransfersDevFlowRecorder.Percent(transfer.BytesTransferred, transfer.BytesToTransfer),
                transfer.BytesTransferred,
                transfer.BytesToTransfer,
                null,
                null,
                transfer.CreatedAt,
                transfer.Request.UseMeteredConnection,
                transfer.Request.LocalFilePath,
                true));
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"Queue failed: {Describe.Error(ex)}", 500);
        }
    }

    static JsonElement IdSchema(string description) => Tool.Schema($$"""
        {
          "type": "object",
          "properties": {
            "id": { "type": "string", "description": "{{description}} The transfers tool lists ids." }
          },
          "required": ["id"]
        }
        """);

    static DevFlowResponse NotRegistered()
        => DevFlowResponse.Error("No IHttpTransferManager is registered in the app. Call services.AddHttpTransfers<TDelegate>() (or AddHttpClientTransfers on plain .NET).", 409);
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="ManagerRegistered">True when the app registered an <see cref="IHttpTransferManager"/>.</param>
/// <param name="Manager">The transfer manager's type.</param>
/// <param name="Monitoring">True while the plugin follows the manager's updates and the transfer store.</param>
/// <param name="Active">Transfers the manager holds now.</param>
/// <param name="ByStatus">Those transfers counted by state.</param>
/// <param name="Completed">Transfers completed since the app started or the last clear.</param>
/// <param name="Failed">Transfers that failed since then.</param>
/// <param name="Canceled">Transfers cancelled one at a time since the plugin started; CancelAll shows as a <c>cleared</c> event instead.</param>
/// <param name="LastError">The last failure: transfer id, HTTP status and exception.</param>
/// <param name="LastErrorAt">When it happened.</param>
/// <param name="AppDelegates">The app's transfer delegates.</param>
/// <param name="EventsPublished">Sequence number of the last event.</param>
/// <param name="Note">What the plugin can and can't see.</param>
/// <param name="Errors">Anything that could not be read.</param>
public sealed record HttpTransfersStatus(
    bool ManagerRegistered,
    string? Manager,
    bool Monitoring,
    int Active,
    IReadOnlyDictionary<string, int> ByStatus,
    int Completed,
    int Failed,
    int Canceled,
    string? LastError,
    DateTimeOffset? LastErrorAt,
    IReadOnlyList<string> AppDelegates,
    long EventsPublished,
    string Note,
    IReadOnlyList<string> Errors);

/// <summary>A transfer, from the <c>transfers</c> and <c>queue_test</c> tools.</summary>
/// <param name="Id">The transfer identifier.</param>
/// <param name="Uri">The remote URI.</param>
/// <param name="Method">The HTTP method.</param>
/// <param name="Direction"><c>upload</c> or <c>download</c>.</param>
/// <param name="Type">The Shiny transfer type.</param>
/// <param name="Status">The transfer state.</param>
/// <param name="Percent">Progress, 0 to 100, when the size is known.</param>
/// <param name="BytesTransferred">Bytes transferred so far.</param>
/// <param name="BytesToTransfer">Total bytes, when known.</param>
/// <param name="BytesPerSecond">For a running transfer, the last speed the plugin saw or worked out.</param>
/// <param name="SpeedAt">When that speed was measured.</param>
/// <param name="CreatedAt">When the transfer was queued.</param>
/// <param name="UseMeteredConnection">Whether it may run on a metered network.</param>
/// <param name="LocalFilePath">The file uploaded from or downloaded to.</param>
/// <param name="Test">True for transfers the <c>queue_test</c> tool queued.</param>
public sealed record TransferInfo(
    string Id,
    string Uri,
    string Method,
    string Direction,
    TransferType Type,
    HttpTransferState Status,
    double? Percent,
    long BytesTransferred,
    long? BytesToTransfer,
    long? BytesPerSecond,
    DateTimeOffset? SpeedAt,
    DateTimeOffset CreatedAt,
    bool UseMeteredConnection,
    string LocalFilePath,
    bool Test);

/// <summary>Result of the <c>cancel</c>, <c>pause</c> and <c>resume</c> tools.</summary>
/// <param name="Id">The transfer.</param>
/// <param name="Action">The tool called.</param>
/// <param name="Before">Its state before.</param>
/// <param name="After">Its state after, or null when the manager no longer holds it.</param>
/// <param name="Removed">True when the manager no longer holds it.</param>
/// <param name="Changed">False when Shiny ignored the call, as it does for a transfer that is already paused, or not paused on resume.</param>
public sealed record TransferActionResult(string Id, string Action, HttpTransferState Before, HttpTransferState? After, bool Removed, bool Changed);

/// <summary>Result of the <c>cancel_all</c> tool.</summary>
/// <param name="Canceled">How many transfers the manager held before.</param>
/// <param name="Remaining">How many it holds after.</param>
public sealed record CancelAllResult(int Canceled, int Remaining);
