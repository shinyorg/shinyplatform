using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;
using Shiny.Net.HttpServer.Routing;

namespace Shiny.Net.HttpServer.MauiDevFlow;

/// <summary>
/// Records what the HTTP server does. A singleton from app startup that attaches to the server when it
/// is created, so requests and state changes before the DevFlow agent starts are kept.
/// </summary>
public sealed class HttpServerDevFlowRecorder
{
    const string Redacted = "(redacted)";

    static readonly HashSet<string> SecretHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization",
        "Proxy-Authorization",
        "Cookie",
        "Set-Cookie"
    };

    readonly string[] ignorePaths;
    int requestCount;
    int failedCount;

    internal HttpServerDevFlowRecorder(HttpServerDevFlowOptions options, bool registeredAfterServer)
    {
        Options = options;
        RegisteredAfterServer = registeredAfterServer;
        ignorePaths = options.IgnorePaths
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => "/" + p.Trim().Trim('/'))
            .ToArray();
        Requests = new DevFlowEventStream<HttpRequestEvent>(options.Capacity);
        Lifecycle = new DevFlowEventStream<HttpLifecycleEvent>(options.Capacity);
    }

    internal HttpServerDevFlowOptions Options { get; }

    /// <summary>
    /// True when the app had registered the server before the plugin, so middleware the app added in
    /// that registration may run outside the plugin's and hide the requests it rejects.
    /// </summary>
    internal bool RegisteredAfterServer { get; }

    /// <summary>Every request the server handled, oldest first.</summary>
    public DevFlowEventStream<HttpRequestEvent> Requests { get; }

    /// <summary>State transitions and network changes, oldest first.</summary>
    public DevFlowEventStream<HttpLifecycleEvent> Lifecycle { get; }

    internal int RequestCount => Volatile.Read(ref requestCount);

    internal int FailedCount => Volatile.Read(ref failedCount);

    /// <summary>Adds the capture middleware and watches the server's events. Runs when the server is created.</summary>
    internal void Attach(HttpServer server)
    {
        server.Use(new DevFlowHttpMiddleware(this));
        server.StateTransitioned += (_, change) => Publish(() => new HttpLifecycleEvent(
            "state",
            change.State.ToString(),
            change.Reason.ToString(),
            Describe.Error(change.Exception),
            [.. server.ListenUrls],
            null));
        server.NetworkAddressesChanged += (_, addresses) => Publish(() => new HttpLifecycleEvent(
            "network",
            server.State.ToString(),
            null,
            null,
            [.. server.ListenUrls],
            [.. addresses.Select(a => a.ToString())]));
    }

    /// <summary>
    /// Snapshots what the client sent, before anything downstream can change it. Null when the request
    /// is ignored. Never throws: a failure here means the request is not recorded.
    /// </summary>
    internal PendingRequest? Begin(HttpContext context)
    {
        try
        {
            var request = context.Request;
            if (IsIgnoredPath(request.Path) || IsIgnoredByPredicate(context))
                return null;

            return new PendingRequest(
                request.Method,
                request.Path,
                string.IsNullOrEmpty(request.QueryString) ? null : request.QueryString,
                request.Protocol,
                request.ContentLength,
                Options.CaptureHeaders ? Headers(request.Headers) : null);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Publishes the finished request. Never throws.</summary>
    internal void Complete(PendingRequest pending, HttpContext context, TimeSpan elapsed, Exception? exception)
    {
        try
        {
            var response = context.Response;
            var aborted = exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested;

            // An exception that escapes the pipeline becomes a 500 written by the connection, unless the
            // response was already under way or the client went away.
            var status = exception is null || response.HasStarted || aborted
                ? response.StatusCode
                : 500;
            var outcome = aborted ? "aborted" : exception is not null || status >= 500 ? "error" : "ok";

            Interlocked.Increment(ref requestCount);
            if (outcome == "error")
                Interlocked.Increment(ref failedCount);

            var user = context.User?.Identity is { IsAuthenticated: true } identity ? identity.Name : null;

            Requests.Publish(new HttpRequestEvent(
                pending.Method,
                pending.Path,
                pending.Query,
                Route(context.Endpoint),
                status,
                outcome,
                Describe.Milliseconds(elapsed),
                RemoteIp(context.Connection),
                user,
                pending.RequestBytes,
                response.ContentLength,
                pending.Protocol,
                context.Connection.ConnectionId,
                Describe.Error(exception),
                pending.RequestHeaders,
                Options.CaptureHeaders ? Headers(response.Headers) : null));
        }
        catch
        {
            // Recording must never break the app's request.
        }
    }

    internal void Clear()
    {
        Interlocked.Exchange(ref requestCount, 0);
        Interlocked.Exchange(ref failedCount, 0);
        Requests.Clear();
        Lifecycle.Clear();
    }

    void Publish(Func<HttpLifecycleEvent> create)
    {
        try
        {
            Lifecycle.Publish(create());
        }
        catch
        {
            // Server events are raised on its lifecycle thread; a recording failure must not reach it.
        }
    }

    bool IsIgnoredPath(string path)
    {
        foreach (var ignored in ignorePaths)
        {
            if (ignored == "/")
                return true;
            if (path.StartsWith(ignored, StringComparison.OrdinalIgnoreCase)
                && (path.Length == ignored.Length || path[ignored.Length] == '/'))
                return true;
        }
        return false;
    }

    bool IsIgnoredByPredicate(HttpContext context)
    {
        if (Options.Ignore is not { } ignore)
            return false;
        try
        {
            return ignore(context);
        }
        catch
        {
            return false;
        }
    }

    static string? Route(Endpoint? endpoint) => endpoint switch
    {
        RouteEndpoint route => route.Template.RawText,
        null => null,
        _ => endpoint.DisplayName
    };

    static string? RemoteIp(ConnectionInfo connection)
    {
        var address = connection.RemoteIpAddress;
        if (address is null)
            return connection.IsTunneled ? "(tunnel)" : null;
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        return address.ToString();
    }

    static Dictionary<string, string> Headers(HeaderDictionary headers)
    {
        var result = new Dictionary<string, string>(headers.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var (name, values) in headers)
            result[name] = SecretHeaders.Contains(name) ? Redacted : values.ToString();
        return result;
    }

    internal sealed record PendingRequest(
        string Method,
        string Path,
        string? Query,
        string Protocol,
        long? RequestBytes,
        Dictionary<string, string>? RequestHeaders);
}

/// <summary>One request handled by the server.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Path">The path the client asked for.</param>
/// <param name="Query">The query string, including the leading <c>?</c>.</param>
/// <param name="Route">The route template that matched, or null when nothing did.</param>
/// <param name="StatusCode">The status sent. An unhandled exception is recorded as 500.</param>
/// <param name="Outcome"><c>ok</c>, <c>error</c> (5xx or an exception) or <c>aborted</c> (the client went away).</param>
/// <param name="DurationMs">Time spent in the pipeline, including middleware inside the plugin's.</param>
/// <param name="RemoteIp">The client's address, as the socket sees it.</param>
/// <param name="User">The authenticated user name, when there is one.</param>
/// <param name="RequestBytes">The request's Content-Length, when it sent one.</param>
/// <param name="ResponseBytes">The response's Content-Length, when it set one.</param>
/// <param name="Protocol">HTTP/1.1, HTTP/2 or HTTP/3.</param>
/// <param name="ConnectionId">The connection the request arrived on.</param>
/// <param name="Error">The exception that escaped the pipeline, if any.</param>
/// <param name="RequestHeaders">Request headers, when header capture is on.</param>
/// <param name="ResponseHeaders">Response headers, when header capture is on.</param>
public sealed record HttpRequestEvent(
    string Method,
    string Path,
    string? Query,
    string? Route,
    int StatusCode,
    string Outcome,
    double DurationMs,
    string? RemoteIp,
    string? User,
    long? RequestBytes,
    long? ResponseBytes,
    string Protocol,
    string ConnectionId,
    string? Error,
    IReadOnlyDictionary<string, string>? RequestHeaders,
    IReadOnlyDictionary<string, string>? ResponseHeaders);

/// <summary>A change in the server's state or network.</summary>
/// <param name="Kind"><c>state</c> for a state transition, <c>network</c> when the machine's addresses changed.</param>
/// <param name="State">The server's state after the change.</param>
/// <param name="Reason">Why the state changed: Requested, Restarting, NetworkChanged, BindFailed, ListenerFaulted or Disposed.</param>
/// <param name="Error">The failure behind the change, when there was one.</param>
/// <param name="ListenUrls">Where the server listens after the change.</param>
/// <param name="Addresses">The machine's addresses, for network changes.</param>
public sealed record HttpLifecycleEvent(
    string Kind,
    string State,
    string? Reason,
    string? Error,
    IReadOnlyList<string> ListenUrls,
    IReadOnlyList<string>? Addresses);
