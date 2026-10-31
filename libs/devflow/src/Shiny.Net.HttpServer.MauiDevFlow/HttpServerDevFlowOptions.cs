namespace Shiny.Net.HttpServer.MauiDevFlow;

/// <summary>Options for the Shiny.Net.HttpServer DevFlow plugin.</summary>
public sealed class HttpServerDevFlowOptions
{
    /// <summary>How many request and lifecycle events the plugin keeps, per stream. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>
    /// Include request and response headers in each request event. Off by default. The values of
    /// <c>Authorization</c>, <c>Proxy-Authorization</c>, <c>Cookie</c> and <c>Set-Cookie</c> are never
    /// recorded; they show as <c>(redacted)</c>.
    /// </summary>
    public bool CaptureHeaders { get; set; }

    /// <summary>
    /// Paths that are not recorded, such as health checks. Each entry matches that path and everything
    /// under it, ignoring case: <c>/health</c> matches <c>/health</c> and <c>/health/live</c> but not
    /// <c>/healthy</c>.
    /// </summary>
    public IList<string> IgnorePaths { get; } = [];

    /// <summary>
    /// Requests for which this returns true are not recorded. Runs before the request is handled, so
    /// only the method, path, headers and connection are known. An exception counts as false.
    /// </summary>
    public Func<HttpContext, bool>? Ignore { get; set; }
}
