# Shiny.Net.HttpServer.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for [Shiny.Net.HttpServer](https://github.com/shinyorg/shinyplatform).
While a .NET MAUI app runs, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can see every
request the embedded server handles, its state and lifecycle, its routes and its tracked WebSockets.

```csharp
#if DEBUG
builder.Services.AddShinyHttpServerDevFlow();   // before AddShinyHttpServer
builder.AddMauiDevFlowAgent();
#endif
builder.Services.AddShinyHttpServer(server => ...);
```

**Call `AddShinyHttpServerDevFlow` before `AddShinyHttpServer`** (and before anything else that adds
middleware). The server runs middleware in the order it was added, and the plugin records requests with
a middleware of its own. Called first, it is the outermost and sees every request, including those that
authentication, CORS, rate limiting or IP filtering reject, and its durations include all the app's
middleware. Called after, it misses those rejected requests. The `status` tool warns when the server was
registered first. The server offers no public way to add middleware ahead of what is already registered.

| Tool | |
|---|---|
| `status` | State, last state change with its reason and error, listen URLs, open connections, route and WebSocket counts, key options, requests recorded and failed |
| `routes` | Method and template of each route, with its authorization, CORS, rate-limit and IP filter policies, body size limit, OpenAPI summary and tags. Filter by `method` or `contains` |
| `websockets` | Tracked sockets: id, user, groups, open or not. Needs `builder.AddWebSocketRegistry()` in the app |
| `restart` | Stops and starts the server, picking up option changes (changes app state) |
| `clear` | Empties the plugin's feeds and counters |

The `requests` stream has one event per request as it completes: method, path, query, matched route,
status, outcome (`ok`, `error` for 5xx or an exception, `aborted` when the client went away), duration,
client address, authenticated user, request and response Content-Length when set, protocol, connection
id, and the exception if the pipeline threw. An exception that escapes the pipeline is recorded as 500,
which is what the server sends unless an app `IExceptionHandler` writes something else.

The `lifecycle` stream has the server's state transitions (Starting, Running, Stopping, Stopped) with the
reason (Requested, Restarting, NetworkChanged, BindFailed, ListenerFaulted, Disposed) and error, and
network address changes when `RebindOnNetworkChange` is on. The plugin attaches when the server is
created, so a start that happened before the DevFlow agent is there too.

```bash
maui devflow extensions watch org.shiny.httpserver requests
```

MCP tools: `ext_http_status`, `ext_http_routes`, `ext_http_websockets`, `ext_http_restart`,
`ext_http_clear`, `ext_http_requests_events`, `ext_http_lifecycle_events`.

## Options

```csharp
builder.Services.AddShinyHttpServerDevFlow(o =>
{
    o.Capacity = 500;                    // events kept per stream (default 1000)
    o.IgnorePaths.Add("/health");        // /health and everything under it
    o.Ignore = ctx => ctx.Request.Headers.ContainsKey("X-Probe");
    o.CaptureHeaders = true;             // off by default
});
```

With `CaptureHeaders`, request and response headers are included, but the values of `Authorization`,
`Proxy-Authorization`, `Cookie` and `Set-Cookie` show as `(redacted)`. Bodies are never captured.

The plugin registers the server in the app's services if the app has not, but never starts it.

## Not yet covered

- Local network permission (`LocalNetworkAccess.Check()`) lives in the separate
  `Shiny.Net.HttpServer.Mobile` package, so it is not reported here.
- Response sizes are known only when the response sets a Content-Length; streamed bodies show none.
