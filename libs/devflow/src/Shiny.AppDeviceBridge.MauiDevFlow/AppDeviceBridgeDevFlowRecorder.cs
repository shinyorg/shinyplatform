using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.AppDeviceBridge.WebView;
using Shiny.MauiDevFlow;
using Shiny.Net.HttpServer;

namespace Shiny.AppDeviceBridge.MauiDevFlow;

/// <summary>
/// Turns the bridge server's <see cref="TrafficRecorder"/> into a feed of bridge calls, and watches the WebView host. A
/// singleton from app startup that attaches when the app's HTTP server is created, so calls and host changes before the
/// DevFlow agent starts are kept.
/// </summary>
public sealed class AppDeviceBridgeDevFlowRecorder
{
    readonly object gate = new();
    readonly HashSet<string> seen = new(StringComparer.Ordinal);
    readonly HashSet<string> hidden = new(StringComparer.Ordinal);
    readonly ConcurrentDictionary<string, BridgeTotals> totals = new(StringComparer.Ordinal);
    int attached;
    int recordedCount;
    int failedCount;

    internal AppDeviceBridgeDevFlowRecorder(AppDeviceBridgeDevFlowOptions options)
    {
        Options = options;
        Traffic = new DevFlowEventStream<BridgeTrafficEvent>(options.Capacity);
        Host = new DevFlowEventStream<WebAppHostEvent>(options.Capacity);
    }

    internal AppDeviceBridgeDevFlowOptions Options { get; }

    /// <summary>Every request the bridge server answered, oldest first.</summary>
    public DevFlowEventStream<BridgeTrafficEvent> Traffic { get; }

    /// <summary>The WebView host's status changes and installed updates, oldest first.</summary>
    public DevFlowEventStream<WebAppHostEvent> Host { get; }

    internal int RecordedCount => Volatile.Read(ref recordedCount);

    internal int FailedCount => Volatile.Read(ref failedCount);

    internal TrafficRecorder? TrafficRecorder { get; private set; }

    internal AppDeviceBridgeServer? BridgeServer { get; private set; }

    internal WebAppHost? WebAppHost { get; private set; }

    internal HttpServer? HttpServer { get; private set; }

    /// <summary>Totals per bridge, since the plugin started or was cleared.</summary>
    internal IReadOnlyDictionary<string, BridgeTotals> Totals => totals;

    /// <summary>
    /// Subscribes to the traffic recorder and the WebView host. Runs when the app's HTTP server is created; only the first
    /// call does anything. Never throws: the server's creation must not fail because of the plugin.
    /// </summary>
    internal void Attach(HttpServer server)
    {
        if (Interlocked.Exchange(ref attached, 1) == 1)
            return;

        try
        {
            HttpServer = server;
            var services = server.Services;
            if (services is null)
                return;

            BridgeServer = services.GetService<AppDeviceBridgeServer>();
            AttachHost(services);

            if (services.GetService<TrafficRecorder>() is { } traffic)
            {
                TrafficRecorder = traffic;
                // Subscribed before the first read, so nothing completed between the two is missed.
                traffic.Changed += OnTrafficChanged;
                OnTrafficChanged(traffic, EventArgs.Empty);
            }
        }
        catch
        {
            // Without a bridge server or a recorder the plugin has nothing to show, and says so in its status.
        }
    }

    void AttachHost(IServiceProvider services)
    {
        try
        {
            // Null when the app has bridges but no web app; throws when its web app options are invalid, which the app
            // finds out about from the host itself.
            if (services.GetService<WebAppHost>() is not { } host)
                return;

            WebAppHost = host;
            host.StatusChanged += (_, status) => PublishHost(() => HostStatusEvent(status));
            host.UpdateInstalled += (_, package) => PublishHost(() => new WebAppHostEvent(
                "update_installed",
                null,
                package.Version.ToString(),
                package.Origin.ToString(),
                null,
                null,
                null,
                null));

            if (host.Status.State != WebAppHostState.NotStarted)
                PublishHost(() => HostStatusEvent(host.Status));
        }
        catch
        {
        }
    }

    static WebAppHostEvent HostStatusEvent(WebAppHostStatus status)
        => new WebAppHostEvent(
            "status",
            status.State.ToString(),
            status.Package?.Version.ToString(),
            status.Package?.Origin.ToString(),
            status.Progress is { } progress && progress.TotalBytes > 0 ? Math.Round(progress.Fraction * 100, 1) : null,
            status.Progress?.BytesReceived,
            status.Progress is { TotalBytes: > 0 } known ? known.TotalBytes : null,
            status.Error);

    void PublishHost(Func<WebAppHostEvent> create)
    {
        try
        {
            Host.Publish(create());
        }
        catch
        {
            // Host events are raised on its background threads; a recording failure must not reach them.
        }
    }

    /// <summary>Raised on the thread that finished a request. Publishes the exchanges not seen yet, oldest first. Never throws.</summary>
    void OnTrafficChanged(object? sender, EventArgs e)
    {
        try
        {
            if (TrafficRecorder is not { } traffic)
                return;

            var held = traffic.Snapshot();
            lock (gate)
            {
                // Newest first: walk backwards so the stream reads in completion order.
                for (var i = held.Count - 1; i >= 0; i--)
                {
                    var exchange = held[i];
                    if (seen.Contains(exchange.Id))
                        continue;

                    Record(exchange);
                }

                // Only what the recorder still holds can come round again.
                seen.Clear();
                foreach (var exchange in held)
                    seen.Add(exchange.Id);
                hidden.IntersectWith(seen);
            }
        }
        catch
        {
            // Recording must never break the app's request.
        }
    }

    void Record(TrafficExchange exchange)
    {
        var classified = Classify(exchange.Method, exchange.Path);
        if (!classified.IsBridgeServer && !Options.IncludeAllTraffic)
            return;

        var outcome = Outcome(exchange);
        Interlocked.Increment(ref recordedCount);
        if (outcome == "error")
            Interlocked.Increment(ref failedCount);

        if (classified.Bridge is { } bridge)
        {
            var bucket = totals.GetOrAdd(bridge, _ => new BridgeTotals());
            bucket.Add(exchange.Elapsed, outcome == "error");
        }

        Traffic.Publish(new BridgeTrafficEvent(
            exchange.Id,
            exchange.StartedOn,
            classified.Kind,
            classified.Bridge,
            classified.Endpoint,
            exchange.Method,
            exchange.Path,
            exchange.QueryString,
            exchange.StatusCode,
            outcome,
            ErrorCode(exchange),
            Describe.Milliseconds(exchange.Elapsed),
            exchange.Origin.ToString(),
            exchange.RemoteAddress,
            exchange.RequestBody.ByteCount,
            exchange.ResponseBody.ByteCount,
            exchange.RequestBody.ContentType,
            exchange.ResponseBody.ContentType,
            Body(exchange.RequestBody, Options.MaxBodyLength),
            Body(exchange.ResponseBody, Options.MaxBodyLength),
            exchange.Error));
    }

    /// <summary>Exchanges the recorder holds that the plugin shows, newest first. Hides what <c>clear</c> cleared.</summary>
    internal IEnumerable<(TrafficExchange Exchange, Classification Class)> Held(bool includeAll)
    {
        if (TrafficRecorder is not { } traffic)
            yield break;

        string[] hiddenNow;
        lock (gate)
            hiddenNow = [.. hidden];
        var skip = hiddenNow.ToHashSet(StringComparer.Ordinal);

        foreach (var exchange in traffic.Snapshot())
        {
            if (skip.Contains(exchange.Id))
                continue;
            var classified = Classify(exchange.Method, exchange.Path);
            if (classified.IsBridgeServer || includeAll || Options.IncludeAllTraffic)
                yield return (exchange, classified);
        }
    }

    internal void Clear()
    {
        lock (gate)
        {
            if (TrafficRecorder is { } traffic)
            {
                foreach (var exchange in traffic.Snapshot())
                    hidden.Add(exchange.Id);
            }
        }
        Interlocked.Exchange(ref recordedCount, 0);
        Interlocked.Exchange(ref failedCount, 0);
        totals.Clear();
        Traffic.Clear();
        Host.Clear();
    }

    internal Classification Classify(string method, string path)
    {
        var endpoint = Endpoint(method, path);
        if (BridgeServer is not { } server)
            return new Classification("app", null, endpoint, false);

        var paths = server.Paths;
        if (AppDeviceBridgeServer.IsUnder(path, paths.Bridge))
        {
            var rest = path.Length > paths.Bridge.Length ? path[(paths.Bridge.Length + 1)..] : "";
            var slash = rest.IndexOf('/');
            var segment = slash < 0 ? rest : rest[..slash];
            return segment switch
            {
                "events" => new Classification("events", null, endpoint, true),
                "host" or "" => new Classification("host", null, endpoint, true),
                _ => new Classification("bridge", segment, endpoint, true)
            };
        }

        if (AppDeviceBridgeServer.IsUnder(path, paths.Host))
            return new Classification("host", null, endpoint, true);

        // Not the bridge server's: one of the app's endpoints, or a file of the web app.
        return new Classification(endpoint is null && WebAppHost is not null ? "webapp" : "app", null, endpoint, false);
    }

    string? Endpoint(string method, string path)
    {
        try
        {
            return HttpServer?.Router.Match(method, path, new RouteValueDictionary()).Endpoint switch
            {
                Shiny.Net.HttpServer.Routing.RouteEndpoint route => route.Template.RawText,
                { } other => other.DisplayName,
                null => null
            };
        }
        catch
        {
            return null;
        }
    }

    internal static string Outcome(TrafficExchange exchange) => exchange.StatusCode switch
    {
        _ when exchange.Error is not null => "error",
        501 => "not_supported",
        401 or 403 or 421 => "refused",
        >= 500 => "error",
        >= 400 => "rejected",
        _ => "ok"
    };

    /// <summary>The <c>code</c> of a bridge error response (<c>not_supported</c>, <c>bridge_failed</c>, <c>bad_request</c>), when it has one.</summary>
    internal static string? ErrorCode(TrafficExchange exchange)
    {
        if (exchange.StatusCode < 400 || exchange.ResponseBody.Text is not { Length: > 0 } text)
            return null;

        try
        {
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                   && doc.RootElement.TryGetProperty("code", out var code)
                   && code.ValueKind == JsonValueKind.String
                ? code.GetString()
                : null;
        }
        catch
        {
            return null;
        }
    }

    internal string? Body(TrafficBody body, int maxLength)
    {
        if (!Options.CaptureBodies)
            return null;

        if (body.State == TrafficBodyState.Empty)
            return null;
        if (body.State == TrafficBodyState.Binary)
            return "(binary)";
        if (body.State == TrafficBodyState.Redacted)
            return "(redacted)";
        if (body.Text is not { } text)
            return null;

        var cut = text.Length > maxLength;
        if (cut)
            text = text[..maxLength];
        return cut || body.State == TrafficBodyState.Truncated ? text + "…" : text;
    }

    internal readonly record struct Classification(string Kind, string? Bridge, string? Endpoint, bool IsBridgeServer);
}

/// <summary>Calls to one bridge.</summary>
sealed class BridgeTotals
{
    long calls;
    long failed;
    long totalTicks;
    long slowestTicks;

    public void Add(TimeSpan elapsed, bool error)
    {
        Interlocked.Increment(ref calls);
        if (error)
            Interlocked.Increment(ref failed);
        Interlocked.Add(ref totalTicks, elapsed.Ticks);

        long slowest;
        do
        {
            slowest = Volatile.Read(ref slowestTicks);
            if (elapsed.Ticks <= slowest)
                break;
        }
        while (Interlocked.CompareExchange(ref slowestTicks, elapsed.Ticks, slowest) != slowest);
    }

    public long Calls => Volatile.Read(ref calls);

    public long Failed => Volatile.Read(ref failed);

    public double AverageMs => Calls == 0 ? 0 : Describe.Milliseconds(TimeSpan.FromTicks(Volatile.Read(ref totalTicks) / Calls));

    public double SlowestMs => Describe.Milliseconds(TimeSpan.FromTicks(Volatile.Read(ref slowestTicks)));
}

/// <summary>One request the bridge server answered.</summary>
/// <param name="Id">The recorder's id for the exchange. Pass it to the <c>traffic</c> tool for headers and full bodies.</param>
/// <param name="StartedOn">When the request arrived.</param>
/// <param name="Kind"><c>bridge</c> for a bridge call, <c>events</c> for the page's event stream (recorded when it closes), <c>host</c> for <c>/_bridge/host</c> and <c>/_host</c>; with <c>IncludeAllTraffic</c>, also <c>webapp</c> (the web app's files) and <c>app</c> (the app's own endpoints).</param>
/// <param name="Bridge">The bridge called: the path segment after the bridge prefix.</param>
/// <param name="Endpoint">The route template that matched, or null when none did.</param>
/// <param name="Method">The HTTP method.</param>
/// <param name="Path">The path, without the query.</param>
/// <param name="Query">The query, with the launch token and other credentials redacted.</param>
/// <param name="StatusCode">The status sent.</param>
/// <param name="Outcome"><c>ok</c>; <c>refused</c> (401, 403 or 421: the bridge policy or host check turned the caller away); <c>not_supported</c> (501: the native service is missing on this platform or not registered); <c>rejected</c> (other 4xx); <c>error</c> (5xx, or the handler threw).</param>
/// <param name="ErrorCode">The bridge error's code, such as <c>not_supported</c>, <c>bridge_failed</c> or <c>bad_request</c>.</param>
/// <param name="DurationMs">Time from the request arriving to the last byte of the response.</param>
/// <param name="Origin"><c>Device</c> (the WebView, or a browser on this device), <c>Network</c> or <c>Tunnel</c>.</param>
/// <param name="RemoteAddress">The caller's address and port, or <c>tunnel</c>.</param>
/// <param name="RequestBytes">The request body's size.</param>
/// <param name="ResponseBytes">The response body's size.</param>
/// <param name="RequestContentType">The request's content type.</param>
/// <param name="ResponseContentType">The response's content type.</param>
/// <param name="RequestBody">The request body's text, cut to the size limit; <c>(binary)</c> or <c>(redacted)</c> when not kept.</param>
/// <param name="ResponseBody">The response body's text, cut to the size limit; <c>(binary)</c> when not text.</param>
/// <param name="Error">The exception message when the handler threw or the response could not be finished.</param>
public sealed record BridgeTrafficEvent(
    string Id,
    DateTimeOffset StartedOn,
    string Kind,
    string? Bridge,
    string? Endpoint,
    string Method,
    string Path,
    string? Query,
    int StatusCode,
    string Outcome,
    string? ErrorCode,
    double DurationMs,
    string Origin,
    string RemoteAddress,
    long RequestBytes,
    long ResponseBytes,
    string? RequestContentType,
    string? ResponseContentType,
    string? RequestBody,
    string? ResponseBody,
    string? Error);

/// <summary>A change in the WebView host.</summary>
/// <param name="Kind"><c>status</c> for a status change, <c>update_installed</c> when an optional update finished installing in the background.</param>
/// <param name="State">NotStarted, Starting, CheckingForUpdate, Downloading, Ready or Failed.</param>
/// <param name="Version">The web app version being served, or the installed update's version.</param>
/// <param name="PackageOrigin"><c>Baseline</c> (the zip compiled into the app) or <c>Installed</c> (a verified download).</param>
/// <param name="ProgressPercent">Download progress, when the total size is known.</param>
/// <param name="BytesReceived">Bytes downloaded so far.</param>
/// <param name="TotalBytes">The download's size, when known.</param>
/// <param name="Error">Why the host failed.</param>
public sealed record WebAppHostEvent(
    string Kind,
    string? State,
    string? Version,
    string? PackageOrigin,
    double? ProgressPercent,
    long? BytesReceived,
    long? TotalBytes,
    string? Error);
