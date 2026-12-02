using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.AppDeviceBridge.WebView;
using Shiny.MauiDevFlow;
using Shiny.Net.HttpServer;

namespace Shiny.AppDeviceBridge.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.AppDeviceBridge. Registered by
/// <see cref="AppDeviceBridgeDevFlowServiceCollectionExtensions.AddShinyAppDeviceBridgeDevFlow"/>.
/// </summary>
public sealed class AppDeviceBridgeDevFlowExtension(AppDeviceBridgeDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.AppDeviceBridge: a live feed of every call the web app makes to the native bridges (bridge, endpoint, status, duration, caller, sizes and bodies); the bridge server's origin, bridges and their endpoints, open event streams and tunnels; the WebView host's status and web app updates; and firing events to the page.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.bridge";

    const string Category = "bridge";

    /// <summary>Tools are published to MCP as <c>ext_bridge_*</c>.</summary>
    public override string? ToolPrefix => "bridge";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "The bridge server's origin and whether it is running, the app id and debug caller rules, where the bridges are mounted, how many bridges are registered and which are unsupported on this platform, open page event streams, tunnels, the WebView host's state and web app version, whether traffic is being recorded, and the events fire_event can send. Start here when the web app cannot reach a bridge or shows nothing.",
            "GET",
            "/status",
            Tool.Sync(_ => GetStatus()),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "bridges",
            "Each registered bridge: its name, whether its native service is supported here, its implementing type, its endpoints (method and route), and calls, failures and durations recorded since the plugin started. Use this to see what the web app can call and which bridge is failing.",
            "GET",
            "/bridges",
            Tool.Sync(request => GetBridges(request.GetString("name"))),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "name": { "type": "string", "description": "Only bridges whose name contains this text." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "traffic",
            "Recent requests to the bridge server, newest first: bridge, endpoint, status, outcome, error code, duration, caller origin and sizes. Pass id for one exchange in full, with its headers (credentials redacted) and bodies. Reads the bridge server's traffic recorder, which keeps the last few hundred requests.",
            "GET",
            "/traffic",
            request => Task.FromResult(GetTraffic(request)),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "id": { "type": "string", "description": "One exchange, in full. Ids come from this tool or the traffic stream." },
                    "bridge": { "type": "string", "description": "Only calls to this bridge, e.g. gps." },
                    "kind": { "type": "string", "enum": ["bridge", "events", "host", "webapp", "app"], "description": "Only this kind of request." },
                    "contains": { "type": "string", "description": "Only requests whose path contains this text." },
                    "failed": { "type": "boolean", "description": "Only requests that did not succeed (any outcome but ok)." },
                    "all": { "type": "boolean", "description": "Include the web app's files and the app's own endpoints, not just the bridge server's paths." },
                    "limit": { "type": "integer", "description": "Most requests to return. Default 50." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "fire_event",
            "Sends an event to the web app over its event stream, as if the native side raised it. Only events the app registered with the plugin (AddEvent in AddShinyAppDeviceBridgeDevFlow) can be sent; status lists them. Returns how many page streams were listening: 0 means the page has not subscribed to that event, so nothing was delivered. Events a bridge maps to a native source, such as GPS readings, cannot be fired.",
            "POST",
            "/fire_event",
            request => Task.FromResult(FireEvent(request)),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "name": { "type": "string", "description": "The event name, e.g. push.received." },
                    "payload": { "description": "The event's payload as JSON, in the shape the page expects." }
                  },
                  "required": ["name"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's traffic and host feeds and its per-bridge totals, and hides the requests recorded so far from the traffic tool. The bridge server, its traffic recorder and the web app are not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "traffic",
            "Every request to the bridge server as it completes: kind, bridge, endpoint, status, outcome (ok, refused, not_supported, rejected, error), bridge error code, duration, caller origin (Device, Network, Tunnel), sizes and bodies. The page's event stream appears when it closes.",
            recorder.Traffic,
            ["kind", "bridge", "method", "path", "statusCode", "outcome", "errorCode", "durationMs", "origin"]);

        builder.MapStream(
            "host",
            "The WebView host's status changes (Starting, CheckingForUpdate, Downloading with progress, Ready, Failed with the error) and optional updates installed in the background.",
            recorder.Host,
            ["kind", "state", "version", "packageOrigin", "progressPercent", "error"]);
    }

    /// <inheritdoc />
    protected override Task StartAsync(IDevFlowExtensionContext context, CancellationToken cancellationToken)
    {
        // The recorder attaches when the server is created. An app that has not created it yet gets it created here,
        // which composes the bridges but does not start the server.
        Server();
        return Task.CompletedTask;
    }

    AppDeviceBridgeServer? Server()
    {
        var server = services.GetService<AppDeviceBridgeServer>();
        if (server is null)
            return null;

        try
        {
            recorder.Attach(server.Http);
        }
        catch
        {
            // The server could not be built; status reports it.
        }
        return server;
    }

    internal BridgeStatus GetStatus()
    {
        var server = Server();
        var traffic = recorder.TrafficRecorder;
        var events = recorder.Options.Events.Values.Select(e => new FireableEventInfo(e.Name, e.PayloadType)).ToList();
        var trafficInfo = new TrafficStatus(
            traffic?.IsRecording ?? false,
            recorder.Held(includeAll: false).Count(),
            recorder.RecordedCount,
            recorder.FailedCount,
            traffic?.Options.MaxExchanges,
            recorder.Options.CaptureBodies,
            recorder.Options.IncludeAllTraffic);

        if (server is null)
        {
            return new BridgeStatus(
                false, null, false, null, null, null, null, null, null, 0, [], 0, [], [], null, trafficInfo, events,
                "No bridge server is registered. The app adds one with UseAppDeviceBridge, or AddAppDeviceBridge on AddShinyHttpServer.");
        }

        var options = server.Options;
        var origin = server.Origin;
        var warnings = new List<string>();
        if (origin is null)
            warnings.Add("The bridge server is not running, so the web app cannot reach the bridges. A MAUI app starts it with UseAppDeviceBridge; otherwise call AppDeviceBridgeServer.StartAsync.");
        if (traffic is null)
            warnings.Add("No traffic recorder is attached, so no bridge calls are recorded.");
        else if (!traffic.IsRecording)
            warnings.Add("The traffic recorder is switched off (TrafficRecorder.IsRecording, or TrafficRecorderOptions.RecordOnStart = false), so no bridge calls are recorded.");

        return new BridgeStatus(
            true,
            origin?.ToString(),
            origin is not null,
            options.AppId,
            options.HostVersion,
            options.Platform,
            options.IsDebug,
            options.AllowAnyCallerInDebug,
            new PathsInfo(server.Paths.BaseWithSlash, server.Paths.Bridge, server.Paths.Host),
            server.Bridges.Count,
            [.. server.Bridges.Where(b => !b.IsSupported).Select(b => b.Name)],
            server.Events.StreamCount,
            [.. server.Tunnels.Select(t => new TunnelInfo(Describe.TypeName(t.GetType()), t.PublicUrl?.ToString()))],
            [.. server.Extensions.Select(e => Describe.TypeName(e.GetType()))],
            WebApp(),
            trafficInfo,
            events,
            warnings.Count == 0 ? null : string.Join(" ", warnings));
    }

    WebAppStatus? WebApp()
    {
        if (recorder.WebAppHost is not { } host)
            return null;

        var status = host.Status;
        return new WebAppStatus(
            status.State.ToString(),
            host.Package?.Version.ToString(),
            host.Package?.Origin.ToString(),
            host.PendingPackage?.Version.ToString(),
            host.DevServer?.ToString(),
            status.Progress is { TotalBytes: > 0 } progress ? Math.Round(progress.Fraction * 100, 1) : null,
            status.Error,
            host.LastCheck is { } check ? new UpdateCheckInfo(check.Status.ToString(), check.Error) : null);
    }

    object GetBridges(string? name)
    {
        if (Server() is not { } server)
            return Array.Empty<BridgeInfo>();

        var endpoints = server.Http.Router.Endpoints;
        return server.Bridges
            .Where(b => b.Name.Matches(name))
            .Select(b =>
            {
                var prefix = $"{server.Paths.Bridge}/{b.Name}";
                recorder.Totals.TryGetValue(b.Name, out var totals);
                return new BridgeInfo(
                    b.Name,
                    b.IsSupported,
                    Describe.TypeName(b.GetType()),
                    prefix,
                    [.. endpoints
                        .Where(e => AppDeviceBridgeServer.IsUnder(e.Template.RawText, prefix))
                        .Select(e => $"{e.Method} {e.Template.RawText}")],
                    totals?.Calls ?? 0,
                    totals?.Failed ?? 0,
                    totals?.AverageMs ?? 0,
                    totals?.SlowestMs ?? 0);
            })
            .ToList();
    }

    DevFlowResponse GetTraffic(DevFlowRequest request)
    {
        // Composes the server and attaches, for an app that has not created it yet.
        Server();

        if (recorder.TrafficRecorder is null)
            return DevFlowResponse.Json(new TrafficPage([], "No traffic recorder is attached, so no bridge calls are recorded."));

        if (request.GetString("id") is { } id)
        {
            var match = recorder.Held(includeAll: true).FirstOrDefault(x => x.Exchange.Id == id);
            return match.Exchange is null
                ? DevFlowResponse.NotFound($"No request with id {id} is held. The traffic recorder keeps only the most recent requests.")
                : DevFlowResponse.Json(Detail(match.Exchange, match.Class));
        }

        var bridge = request.GetString("bridge");
        var kind = request.GetString("kind");
        var contains = request.GetString("contains");
        var failed = request.GetBool("failed");
        var limit = Math.Max(1, request.GetInt("limit", 50));

        var items = recorder.Held(request.GetBool("all"))
            .Where(x => bridge is null || string.Equals(x.Class.Bridge, bridge, StringComparison.OrdinalIgnoreCase))
            .Where(x => kind is null || string.Equals(x.Class.Kind, kind, StringComparison.OrdinalIgnoreCase))
            .Where(x => x.Exchange.Path.Matches(contains))
            .Where(x => !failed || AppDeviceBridgeDevFlowRecorder.Outcome(x.Exchange) != "ok")
            .Take(limit)
            .Select(x => Summary(x.Exchange, x.Class))
            .ToList();

        return DevFlowResponse.Json(new TrafficPage(
            items,
            recorder.TrafficRecorder.IsRecording ? null : "The traffic recorder is switched off; nothing new is recorded."));
    }

    static TrafficSummary Summary(TrafficExchange exchange, AppDeviceBridgeDevFlowRecorder.Classification classified) => new(
        exchange.Id,
        exchange.StartedOn,
        classified.Kind,
        classified.Bridge,
        classified.Endpoint,
        exchange.Method,
        exchange.Target,
        exchange.StatusCode,
        AppDeviceBridgeDevFlowRecorder.Outcome(exchange),
        AppDeviceBridgeDevFlowRecorder.ErrorCode(exchange),
        Describe.Milliseconds(exchange.Elapsed),
        exchange.Origin.ToString(),
        exchange.RequestBody.ByteCount,
        exchange.ResponseBody.ByteCount,
        exchange.Error);

    TrafficDetail Detail(TrafficExchange exchange, AppDeviceBridgeDevFlowRecorder.Classification classified) => new(
        Summary(exchange, classified),
        exchange.RemoteAddress,
        exchange.RequestHeaders.ToDictionary(h => h.Name, h => h.Value, StringComparer.OrdinalIgnoreCase),
        exchange.ResponseHeaders.ToDictionary(h => h.Name, h => h.Value, StringComparer.OrdinalIgnoreCase),
        exchange.RequestBody.ContentType,
        exchange.ResponseBody.ContentType,
        exchange.RequestBody.State.ToString(),
        exchange.ResponseBody.State.ToString(),
        recorder.Body(exchange.RequestBody, int.MaxValue),
        recorder.Body(exchange.ResponseBody, int.MaxValue));

    DevFlowResponse FireEvent(DevFlowRequest request)
    {
        if (request.GetString("name") is not { } name)
            return DevFlowResponse.Error("name is required.");

        if (!recorder.Options.Events.TryGetValue(name, out var fireable))
        {
            var known = recorder.Options.Events.Keys.ToList();
            return DevFlowResponse.Error(
                $"'{name}' is not an event the plugin can fire. " +
                (known.Count == 0 ? "None are registered. " : $"Registered: {string.Join(", ", known)}. ") +
                "The app registers events with AddShinyAppDeviceBridgeDevFlow(o => o.AddEvent(name, typeInfo)), using the bridge's own contract type, or o.AddEvent(name) for raw JSON.",
                404);
        }

        if (Server() is not { } server)
            return DevFlowResponse.Error("No bridge server is registered.", 409);

        var payload = Payload(request);

        int listeners;
        try
        {
            listeners = fireable.Publish(server.Events, payload);
        }
        catch (InvalidOperationException ex)
        {
            return DevFlowResponse.Error(
                $"'{name}' cannot be fired: {ex.Message} A bridge either maps it to a native source, which only the device can raise, or publishes it as a different type than the one registered with AddEvent.",
                409);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
        {
            return DevFlowResponse.Error($"The payload is not a valid {fireable.PayloadType}: {Describe.Error(ex)}");
        }

        return DevFlowResponse.Json(new FireEventResult(
            name,
            listeners,
            listeners > 0,
            listeners > 0 ? null : $"No page stream is subscribed to this event, so nothing was delivered. The page subscribes with {server.Paths.Bridge}/events?topics={name}."));
    }

    /// <summary>The payload as sent: a property of the JSON body, or a query value read as JSON, or as a string when it is not JSON.</summary>
    static JsonElement Payload(DevFlowRequest request)
    {
        if (request.BodyJson is { ValueKind: JsonValueKind.Object } body)
        {
            foreach (var property in body.EnumerateObject())
            {
                if (string.Equals(property.Name, "payload", StringComparison.OrdinalIgnoreCase))
                    return property.Value.Clone();
            }
        }

        if (request.GetParameter("payload") is not { } raw)
            return JsonSerializer.SerializeToElement<string?>(null, BridgeDevFlowJsonContext.Default.String);

        try
        {
            using var doc = JsonDocument.Parse(raw);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(raw, BridgeDevFlowJsonContext.Default.String);
        }
    }
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="Registered">False when the app has no bridge server.</param>
/// <param name="Origin">Where this device reaches the server, while it runs.</param>
/// <param name="IsRunning">True when the server is serving.</param>
/// <param name="AppId">The app id the bridge server was configured with.</param>
/// <param name="HostVersion">The native host's version, as the page sees it.</param>
/// <param name="Platform">The platform the page is told it runs on.</param>
/// <param name="IsDebug">True in a debug build.</param>
/// <param name="AllowAnyCallerInDebug">When true in a debug build, any caller not coming through a tunnel may call the bridges.</param>
/// <param name="Paths">Where the web app, the bridges and the host routes are mounted.</param>
/// <param name="Bridges">How many bridges are registered.</param>
/// <param name="Unsupported">Bridges whose native service is missing on this platform.</param>
/// <param name="EventStreams">Page event streams open right now. A page usually holds one.</param>
/// <param name="Tunnels">Tunnels and their public address while open.</param>
/// <param name="Extensions">Bridge server extensions, such as the WebView host.</param>
/// <param name="WebApp">The WebView host, or null when the app has none.</param>
/// <param name="Traffic">Whether traffic is recorded, and what the plugin has seen.</param>
/// <param name="FireableEvents">Events <c>fire_event</c> can send.</param>
/// <param name="Warning">Why the plugin may show nothing.</param>
public sealed record BridgeStatus(
    bool Registered,
    string? Origin,
    bool IsRunning,
    string? AppId,
    string? HostVersion,
    string? Platform,
    bool? IsDebug,
    bool? AllowAnyCallerInDebug,
    PathsInfo? Paths,
    int Bridges,
    IReadOnlyList<string> Unsupported,
    int EventStreams,
    IReadOnlyList<TunnelInfo> Tunnels,
    IReadOnlyList<string> Extensions,
    WebAppStatus? WebApp,
    TrafficStatus Traffic,
    IReadOnlyList<FireableEventInfo> FireableEvents,
    string? Warning);

/// <summary>Where the bridge server mounts things.</summary>
public sealed record PathsInfo(string Base, string Bridge, string Host);

/// <summary>A tunnel, and its public address while open.</summary>
public sealed record TunnelInfo(string Type, string? PublicUrl);

/// <summary>The WebView host.</summary>
/// <param name="State">NotStarted, Starting, CheckingForUpdate, Downloading, Ready or Failed.</param>
/// <param name="Version">The web app version being served.</param>
/// <param name="PackageOrigin"><c>Baseline</c> or <c>Installed</c>.</param>
/// <param name="PendingVersion">An installed update not yet served.</param>
/// <param name="DevServer">The dev server pages come from, when one answered at startup.</param>
/// <param name="ProgressPercent">Download progress of a required update.</param>
/// <param name="Error">Why the host failed.</param>
/// <param name="LastCheck">The last update check.</param>
public sealed record WebAppStatus(
    string State,
    string? Version,
    string? PackageOrigin,
    string? PendingVersion,
    string? DevServer,
    double? ProgressPercent,
    string? Error,
    UpdateCheckInfo? LastCheck);

/// <summary>An update check: Disabled, Unavailable, UpToDate, Available and so on, with the error.</summary>
public sealed record UpdateCheckInfo(string Status, string? Error);

/// <summary>Traffic recording.</summary>
/// <param name="Recording">True while the traffic recorder records.</param>
/// <param name="Held">Requests the traffic tool can show now.</param>
/// <param name="Recorded">Requests the plugin recorded since it started or was cleared.</param>
/// <param name="Failed">Of those, how many returned 5xx or threw.</param>
/// <param name="MaxExchanges">How many requests the traffic recorder keeps.</param>
/// <param name="CapturingBodies">True when events include body text.</param>
/// <param name="IncludingAllTraffic">True when requests that are not the bridge server's are recorded too.</param>
public sealed record TrafficStatus(
    bool Recording,
    int Held,
    int Recorded,
    int Failed,
    int? MaxExchanges,
    bool CapturingBodies,
    bool IncludingAllTraffic);

/// <summary>An event <c>fire_event</c> can send, and the type its payload is read as.</summary>
public sealed record FireableEventInfo(string Name, string PayloadType);

/// <summary>A bridge, from the <c>bridges</c> tool.</summary>
/// <param name="Name">The route segment.</param>
/// <param name="IsSupported">False when the native service is missing on this platform.</param>
/// <param name="Type">The implementing type.</param>
/// <param name="Prefix">Where it is mounted.</param>
/// <param name="Endpoints">Its routes, as <c>METHOD template</c>.</param>
/// <param name="Calls">Calls recorded since the plugin started or was cleared.</param>
/// <param name="Failed">Of those, how many returned 5xx or threw.</param>
/// <param name="AverageMs">Average duration.</param>
/// <param name="SlowestMs">Slowest duration.</param>
public sealed record BridgeInfo(
    string Name,
    bool IsSupported,
    string Type,
    string Prefix,
    IReadOnlyList<string> Endpoints,
    long Calls,
    long Failed,
    double AverageMs,
    double SlowestMs);

/// <summary>Result of the <c>traffic</c> tool.</summary>
public sealed record TrafficPage(IReadOnlyList<TrafficSummary> Requests, string? Message);

/// <summary>One request, from the <c>traffic</c> tool.</summary>
public sealed record TrafficSummary(
    string Id,
    DateTimeOffset StartedOn,
    string Kind,
    string? Bridge,
    string? Endpoint,
    string Method,
    string Target,
    int StatusCode,
    string Outcome,
    string? ErrorCode,
    double DurationMs,
    string Origin,
    long RequestBytes,
    long ResponseBytes,
    string? Error);

/// <summary>One request in full, from the <c>traffic</c> tool with an id.</summary>
public sealed record TrafficDetail(
    TrafficSummary Request,
    string RemoteAddress,
    IReadOnlyDictionary<string, string> RequestHeaders,
    IReadOnlyDictionary<string, string> ResponseHeaders,
    string? RequestContentType,
    string? ResponseContentType,
    string RequestBodyState,
    string ResponseBodyState,
    string? RequestBody,
    string? ResponseBody);

/// <summary>Result of <c>fire_event</c>.</summary>
/// <param name="Name">The event sent.</param>
/// <param name="Listeners">Page streams subscribed to it when it was sent.</param>
/// <param name="Delivered">True when at least one stream was listening.</param>
/// <param name="Message">Why nothing was delivered.</param>
public sealed record FireEventResult(string Name, int Listeners, bool Delivered, string? Message);
