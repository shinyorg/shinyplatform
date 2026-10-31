using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Shiny.Data.Sync;
using Shiny.Data.Sync.Infrastructure;
using Shiny.Net;
using Shiny.Power;

// Shiny's managed outbox loop is process-wide (a static "running" flag and a static progress event), so
// tests that sync must not overlap.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Shiny.MauiDevFlow.Tests;

/// <summary>
/// The app as the tests see it: Shiny's real <see cref="HttpClientDataSyncManager"/>, outbox loop, inbox
/// processor and REST transport registered with <c>AddDataSync</c>, a real file-system store in a temp
/// folder, and the named HttpClient pointed at an in-process server. Shiny's startup tasks run, as they
/// do in an app.
/// </summary>
sealed class SyncTestHost : IAsyncDisposable
{
    public const string Base = "http://sync.test";

    readonly string folder;

    static SyncTestHost() => Json.AddContext(SyncTestJsonContext.Default);

    SyncTestHost(PluginHost plugin, SyncServer server, string folder)
    {
        Plugin = plugin;
        Server = server;
        this.folder = folder;
    }

    public PluginHost Plugin { get; }
    public SyncServer Server { get; }
    public IServiceProvider Services => Plugin.Services;
    public IDataSyncManager Manager => Services.GetRequiredService<IDataSyncManager>();
    public AppSyncDelegate AppDelegate => Services.GetRequiredService<AppSyncDelegate>();

    public static async Task<SyncTestHost> StartAsync(Action<Shiny.Data.Sync.MauiDevFlow.DataSyncDevFlowOptions>? configure = null)
    {
        await WaitForIdleAsync();

        var folder = Path.Combine(Path.GetTempPath(), "shiny-devflow-tests", Guid.NewGuid().ToString("N"));
        var server = new SyncServer();

        var services = new ServiceCollection();
        services.AddLogging();
        // The environment, not the library under test: always online, a battery for Shiny's job runner
        // (AddBattery registers none on plain .NET for macOS and Windows), and a store of our own.
        services.AddSingleton<IConnectivity>(new OnlineConnectivity());
        services.AddSingleton<IBattery, PluggedInBattery>();
        services.AddDefaultRepository(new DirectoryInfo(folder));

        services.AddDataSync<AppSyncDelegate>(sync =>
        {
            sync.RegisterEndpoint<Note>($"{Base}/notes", e =>
            {
                e.MaxAttempts = 2;
                e.RetryBaseDelay = TimeSpan.FromMinutes(1);
            });
            // Manual-only: PullAll skips it.
            sync.RegisterEndpoint<Tag>($"{Base}/tags", e =>
            {
                e.Direction = SyncDirection.PullOnly;
                e.MinPullInterval = null;
            });
            // Its pulls fail.
            sync.RegisterEndpoint<Photo>($"{Base}/broken", e => e.DefaultConflictPolicy = ConflictPolicy.ServerWins);
        });
        services.AddHttpClient(RestSyncTransport.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => server);

        // What the app adds in a debug build. The agent finds the plugin in the services.
        services.AddShinyDataSyncDevFlow(configure);

        var provider = services.BuildServiceProvider();
        await provider.UseShiny();
        return new SyncTestHost(PluginHost.Start(provider), server, folder);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            Server.ReleaseAll();
            await Manager.CancelAll();
        }
        catch
        {
        }
        await WaitForIdleAsync();
        await Plugin.DisposeAsync();
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch
        {
        }
    }

    /// <summary>Waits for Shiny's outbox loop, which is static, to finish from a previous test.</summary>
    static async Task WaitForIdleAsync()
    {
        var running = typeof(HttpClientDataSyncManager).GetField("isRunning", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("HttpClientDataSyncManager.isRunning not found; the test host needs updating for this Shiny version.");
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while ((bool)running.GetValue(null)! && DateTime.UtcNow < deadline)
            await Task.Delay(25);
    }
}

public record Note(string Identifier, string Text) : ISyncEntity;
public record Tag(string Identifier, string Name) : ISyncEntity;
public record Photo(string Identifier, string Caption) : ISyncEntity;

[JsonSerializable(typeof(Note))]
[JsonSerializable(typeof(Tag))]
[JsonSerializable(typeof(Photo))]
partial class SyncTestJsonContext : JsonSerializerContext;

public class AppSyncDelegate : IDataSyncDelegate
{
    public List<string> Sent { get; } = [];
    public List<(string EntityId, int StatusCode)> Errors { get; } = [];
    public List<(string Endpoint, SyncVerb Verb, string Payload)> Received { get; } = [];
    public List<string> Conflicts { get; } = [];

    public Task OnSent(SyncOperation operation, string? responseBody)
    {
        lock (Sent)
            Sent.Add(operation.EntityIdentifier);
        return Task.CompletedTask;
    }

    public Task OnError(SyncOperation operation, int statusCode, Exception ex)
    {
        lock (Errors)
            Errors.Add((operation.EntityIdentifier, statusCode));
        return Task.CompletedTask;
    }

    public Task OnReceived(SyncReceivedItem item)
    {
        lock (Received)
            Received.Add((item.EndpointKey, item.Verb, item.RawPayload));
        return Task.CompletedTask;
    }

    public Task<ConflictResolution> OnConflict(SyncOperation operation, string remotePayload)
    {
        lock (Conflicts)
            Conflicts.Add(operation.EntityIdentifier);
        return Task.FromResult(ConflictResolution.AcceptRemote);
    }
}

sealed class OnlineConnectivity : IConnectivity
{
    public ConnectionTypes ConnectionTypes => ConnectionTypes.Wifi;
    public NetworkAccess Access => NetworkAccess.Internet;
    public event EventHandler? Changed { add { } remove { } }
}

public class PluggedInBattery : IBattery
{
    public BatteryState Status => BatteryState.Charging;
    public double Level => 1;
    public BatteryPowerSource PowerSource => BatteryPowerSource.AC;
    public EnergySaverStatus EnergySaverStatus => EnergySaverStatus.Off;
    public event EventHandler? Changed { add { } remove { } }
}

/// <summary>
/// An in-process sync server for the transport's HttpClient. Sends to <c>/notes</c> answer by the note's
/// text: <c>conflict</c> is a 409 with the server's copy, <c>reject</c> a 400, <c>flaky</c> a 503, <c>hold</c>
/// waits until released or cancelled; anything else is a 201. <c>GET /notes</c> returns two items and
/// cursor c1, <c>GET /tags</c> one item and cursor t1; <c>/broken</c> is a 500.
/// </summary>
sealed class SyncServer : HttpMessageHandler
{
    readonly CancellationTokenSource release = new();

    public List<string> Requests { get; } = [];

    public void ReleaseAll() => release.Cancel();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.PathAndQuery;
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        lock (Requests)
            Requests.Add($"{request.Method} {path}");

        if (request.Method == HttpMethod.Get && path.StartsWith("/notes"))
            return Json(HttpStatusCode.OK, """{ "cursor": "c1", "hasMore": false, "items": [ { "id": "n1", "verb": "Create", "payload": { "identifier": "n1", "text": "from server" } }, { "id": "n2", "verb": "Delete", "payload": null } ] }""");
        if (request.Method == HttpMethod.Get && path.StartsWith("/tags"))
            return Json(HttpStatusCode.OK, """{ "cursor": "t1", "items": [ { "id": "t1", "verb": "Update", "payload": { "identifier": "t1", "name": "urgent" } } ] }""");
        if (path.StartsWith("/broken"))
            return Json(HttpStatusCode.InternalServerError, """{ "error": "down" }""");

        if (path.StartsWith("/notes") && body is not null)
        {
            if (body.Contains("\"conflict\""))
                return Json(HttpStatusCode.Conflict, """{ "identifier": "n-conflict", "text": "server copy" }""");
            if (body.Contains("\"reject\""))
                return Json(HttpStatusCode.BadRequest, """{ "error": "text is not allowed" }""");
            if (body.Contains("\"flaky\""))
                return Json(HttpStatusCode.ServiceUnavailable, "");
            if (body.Contains("\"hold\""))
            {
                using var both = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, release.Token);
                try
                {
                    await Task.Delay(Timeout.Infinite, both.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                }
                cancellationToken.ThrowIfCancellationRequested();
            }
            return Json(HttpStatusCode.Created, body);
        }
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    // The client factory rotates handlers; this one lives for the test.
    protected override void Dispose(bool disposing)
    {
    }

    static HttpResponseMessage Json(HttpStatusCode status, string json)
        => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}
