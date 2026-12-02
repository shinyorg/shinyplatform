using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;
using Shiny.Net.HttpServer.Cors;
using Shiny.Net.HttpServer.OpenApi;
using Shiny.Net.HttpServer.RateLimiting;
using Shiny.Net.HttpServer.Routing;
using Shiny.Net.HttpServer.Security;
using Shiny.Net.HttpServer.WebSockets;

namespace Shiny.Net.HttpServer.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.Net.HttpServer. Registered by
/// <see cref="HttpServerDevFlowServiceCollectionExtensions.AddShinyHttpServerDevFlow"/>.
/// </summary>
public sealed class HttpServerDevFlowExtension(HttpServerDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.Net.HttpServer: a live feed of every request with its route, status, duration and caller; the server's state, listen URLs and lifecycle; registered routes with their auth, CORS and rate-limit policies; and tracked WebSockets.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.httpserver";

    const string Category = "http";

    /// <summary>Tools are published to MCP as <c>ext_http_*</c>.</summary>
    public override string? ToolPrefix => "http";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "The HTTP server's state, the last state change with its reason and error, the URLs it listens on, open connections, route and WebSocket counts, key options, and how many requests were recorded and failed. Start here when a device or client cannot reach the server.",
            "GET",
            "/status",
            Tool.Sync(_ => GetStatus()),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "routes",
            "Routes registered on the server: method, template, and the policies on each (authorization, CORS, rate limiting, IP filter, body size limit), with the OpenAPI summary and tags. Use this to see why a request got 404, 405, 401 or 429.",
            "GET",
            "/routes",
            Tool.Sync(request =>
            {
                var method = request.GetString("method");
                var contains = request.GetString("contains");
                return Server().Router.Endpoints
                    .Where(e => method is null || e.Method.Equals(method, StringComparison.OrdinalIgnoreCase))
                    .Where(e => e.Template.RawText.Matches(contains))
                    .Select(RouteInfo.From)
                    .ToList();
            }),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "method": { "type": "string", "description": "Only routes for this HTTP method, e.g. GET." },
                    "contains": { "type": "string", "description": "Only routes whose template contains this text." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "websockets",
            "WebSockets the server is tracking: id, user, groups and whether each is open. Only available when the app registered the WebSocket registry with AddWebSocketRegistry.",
            "GET",
            "/websockets",
            Tool.Sync(_ => GetWebSockets()),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "restart",
            "Stops and starts the HTTP server, picking up any change to its options. Connections are closed. Starts a stopped server. Watch the lifecycle stream for the result.",
            "POST",
            "/restart",
            async request =>
            {
                var server = Server();
                try
                {
                    await server.RestartAsync(request.CancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    return DevFlowResponse.Error($"Restart failed: {Describe.Error(ex)}", 500);
                }
                return DevFlowResponse.Json(GetStatus());
            },
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's request and lifecycle feeds and its counters. The server is not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "requests",
            "Every request as it completes: method, path, matched route, status, duration, outcome, client address, user, sizes and the error if the pipeline threw.",
            recorder.Requests,
            ["method", "path", "route", "statusCode", "durationMs", "outcome", "remoteIp", "user", "error"]);

        builder.MapStream(
            "lifecycle",
            "State transitions (starting, running, stopping, stopped) with the reason and error, and network address changes.",
            recorder.Lifecycle,
            ["kind", "state", "reason", "error", "listenUrls"]);
    }

    // Resolving creates the server if the app has not yet, which applies the app's configuration once.
    HttpServer Server() => services.GetRequiredService<HttpServer>();

    internal HttpServerStatus GetStatus()
    {
        var server = Server();
        var options = server.Options;
        var last = server.LastStateChange;
        var registry = services.GetService<IWebSocketRegistry>();

        return new HttpServerStatus(
            server.State.ToString(),
            server.IsRunning,
            last is null ? null : new StateChangeInfo(last.State.ToString(), last.Reason.ToString(), Describe.Error(last.Exception)),
            server.ListenUrls,
            server.ActiveConnections,
            server.Router.Endpoints.Count,
            registry?.Count,
            new ServerOptionsInfo(
                options.Endpoints.Count > 0
                    ? [.. options.Endpoints.Select(e => $"{(e.Https is null ? "http" : "https")}://{e.Address}:{e.Port}")]
                    : [$"{(options.Https is null ? "http" : "https")}://{options.Address}:{options.Port}"],
                options.MaxConcurrentConnections,
                options.RebindOnNetworkChange,
                options.RecoverFromListenerFaults,
                options.UseForwardedHeaders,
                options.HideExceptionDetails,
                options.Limits.MaxRequestBodySize,
                options.Limits.MaxRequestsPerConnection,
                Describe.Milliseconds(options.Limits.KeepAliveTimeout)),
            recorder.RequestCount,
            recorder.FailedCount,
            recorder.Options.CaptureHeaders,
            recorder.RegisteredAfterServer
                ? "AddShinyHttpServerDevFlow was called after the server was registered. Middleware the app added before it runs outside the plugin, so requests it rejects (authentication, CORS, rate limiting, IP filtering) may be missing from the requests stream. Call AddShinyHttpServerDevFlow first."
                : null);
    }

    object GetWebSockets()
    {
        var registry = services.GetService<IWebSocketRegistry>();
        if (registry is null)
            return new WebSocketsInfo(false, 0, [], "No WebSocket registry is registered. The app adds one with builder.AddWebSocketRegistry().");

        return new WebSocketsInfo(
            true,
            registry.Count,
            [.. registry.Connections.Select(c => new WebSocketInfo(c.Id, c.User, [.. c.Groups], c.Socket.IsOpen, c.Socket.SubProtocol))],
            null);
    }
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="State">Stopped, Starting, Running or Stopping.</param>
/// <param name="IsRunning">True when the server is accepting connections.</param>
/// <param name="LastStateChange">The most recent transition, with its reason and error.</param>
/// <param name="ListenUrls">Where the server listens. Empty while stopped.</param>
/// <param name="ActiveConnections">Connections open right now.</param>
/// <param name="Routes">How many routes are registered.</param>
/// <param name="WebSockets">Tracked WebSockets, or null when the app has no WebSocket registry.</param>
/// <param name="Options">Key server options.</param>
/// <param name="RequestsRecorded">Requests the plugin recorded since it started or was cleared.</param>
/// <param name="RequestsFailed">Of those, how many returned 5xx or threw.</param>
/// <param name="CapturingHeaders">True when request events include headers.</param>
/// <param name="Warning">Set when the plugin may miss requests because of registration order.</param>
public sealed record HttpServerStatus(
    string State,
    bool IsRunning,
    StateChangeInfo? LastStateChange,
    IReadOnlyList<string> ListenUrls,
    int ActiveConnections,
    int Routes,
    int? WebSockets,
    ServerOptionsInfo Options,
    int RequestsRecorded,
    int RequestsFailed,
    bool CapturingHeaders,
    string? Warning);

/// <summary>A server state transition.</summary>
public sealed record StateChangeInfo(string State, string Reason, string? Error);

/// <summary>The server options that matter when debugging reachability and limits.</summary>
/// <param name="Endpoints">Configured addresses, before binding.</param>
/// <param name="MaxConcurrentConnections">Connection cap, or null for none.</param>
/// <param name="RebindOnNetworkChange">Rebinds when the device changes networks.</param>
/// <param name="RecoverFromListenerFaults">Restarts a listener that dies.</param>
/// <param name="UseForwardedHeaders">Trusts X-Forwarded-* headers.</param>
/// <param name="HideExceptionDetails">Hides exception details in 500 responses.</param>
/// <param name="MaxRequestBodySize">Default body size limit in bytes, or null for none.</param>
/// <param name="MaxRequestsPerConnection">Keep-alive request cap per connection.</param>
/// <param name="KeepAliveTimeoutMs">Idle keep-alive timeout.</param>
public sealed record ServerOptionsInfo(
    IReadOnlyList<string> Endpoints,
    int? MaxConcurrentConnections,
    bool RebindOnNetworkChange,
    bool RecoverFromListenerFaults,
    bool UseForwardedHeaders,
    bool HideExceptionDetails,
    long? MaxRequestBodySize,
    long? MaxRequestsPerConnection,
    double KeepAliveTimeoutMs);

/// <summary>A route, from the <c>routes</c> tool.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Template">The route template.</param>
/// <param name="Authorization"><c>anonymous</c>, <c>required</c> with any policies and roles, or null when not set.</param>
/// <param name="Cors">The CORS policy name, <c>disabled</c>, or null for the default.</param>
/// <param name="RateLimit">The rate-limit policy name, <c>disabled</c>, or null for the default.</param>
/// <param name="IpFilter">The IP filter policy name, <c>disabled</c>, or null for the default.</param>
/// <param name="MaxRequestBodySize">The route's body size limit: bytes, <c>unlimited</c>, or null for the server default.</param>
/// <param name="Summary">The OpenAPI summary.</param>
/// <param name="Tags">The OpenAPI tags.</param>
/// <param name="Module">The module or type that mapped the route, when known.</param>
/// <param name="Metadata">Other metadata on the route, by type.</param>
public sealed record RouteInfo(
    string Method,
    string Template,
    string? Authorization,
    string? Cors,
    string? RateLimit,
    string? IpFilter,
    string? MaxRequestBodySize,
    string? Summary,
    IReadOnlyList<string> Tags,
    string? Module,
    IReadOnlyList<string> Metadata)
{
    static readonly HashSet<Type> Described =
    [
        typeof(AuthorizationMetadata),
        typeof(AuthorizeAttribute),
        typeof(AllowAnonymousAttribute),
        typeof(CorsMetadata),
        typeof(RateLimitMetadata),
        typeof(IpFilterMetadata),
        typeof(RequestSizeLimitAttribute),
        typeof(DisableRequestSizeLimitAttribute),
        typeof(ApiOperation),
        typeof(EndpointOwner)
    ];

    internal static RouteInfo From(RouteEndpoint endpoint)
    {
        var api = endpoint.GetMetadata<ApiOperation>();
        return new RouteInfo(
            endpoint.Method,
            endpoint.Template.RawText,
            DescribeAuthorization(endpoint.GetMetadata<AuthorizationMetadata>()),
            Policy(endpoint.GetMetadata<CorsMetadata>() is { } cors ? (cors.PolicyName, cors.Disabled) : null),
            Policy(endpoint.GetMetadata<RateLimitMetadata>() is { } rate ? (rate.PolicyName, rate.Disabled) : null),
            Policy(endpoint.GetMetadata<IpFilterMetadata>() is { } ip ? (ip.PolicyName, ip.Disabled) : null),
            SizeLimit(endpoint),
            api?.Summary,
            api is null ? [] : [.. api.Tags],
            endpoint.GetMetadata<EndpointOwner>() is { } owner ? Describe.TypeName(owner.OwnerType) : null,
            [.. endpoint.Metadata
                .Select(m => m.GetType())
                .Where(t => !Described.Contains(t))
                .Select(Describe.TypeName)
                .Distinct()]);
    }

    static string? DescribeAuthorization(AuthorizationMetadata? auth)
    {
        if (auth is null)
            return null;
        if (auth.AllowAnonymous)
            return "anonymous";
        if (!auth.Required)
            return null;

        var parts = new List<string> { "required" };
        if (auth.Policies.Count > 0)
            parts.Add($"policies: {string.Join(", ", auth.Policies)}");
        if (auth.Roles.Count > 0)
            parts.Add($"roles: {string.Join(", ", auth.Roles)}");
        return string.Join("; ", parts);
    }

    static string? Policy((string? Name, bool Disabled)? policy) => policy switch
    {
        null => null,
        { Disabled: true } => "disabled",
        { Name: { } name } => name,
        _ => null
    };

    // The last size metadata wins, as it does in the server.
    static string? SizeLimit(RouteEndpoint endpoint)
    {
        for (var i = endpoint.Metadata.Count - 1; i >= 0; i--)
        {
            switch (endpoint.Metadata[i])
            {
                case RequestSizeLimitAttribute limit:
                    return limit.Bytes.ToString(System.Globalization.CultureInfo.InvariantCulture);
                case DisableRequestSizeLimitAttribute:
                    return "unlimited";
            }
        }
        return null;
    }
}

/// <summary>Result of the <c>websockets</c> tool.</summary>
/// <param name="Registered">False when the app has no WebSocket registry.</param>
/// <param name="Count">How many sockets are tracked.</param>
/// <param name="Connections">The tracked sockets.</param>
/// <param name="Message">Why there is nothing to show, when there is not.</param>
public sealed record WebSocketsInfo(bool Registered, int Count, IReadOnlyList<WebSocketInfo> Connections, string? Message);

/// <summary>One tracked WebSocket.</summary>
public sealed record WebSocketInfo(string Id, string? User, IReadOnlyList<string> Groups, bool IsOpen, string? SubProtocol);
