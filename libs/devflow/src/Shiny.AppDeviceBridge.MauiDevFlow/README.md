# Shiny.AppDeviceBridge.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for [Shiny.AppDeviceBridge](https://github.com/shinyorg/webapphost).
While a .NET MAUI app runs its web app, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can see
every call the page makes to the native bridges, the bridge server and WebView host's state, and send events to
the page.

AppDeviceBridge ships its own simulator (`shiny-bridge-sim`), which stands in for the device when there is none.
This plugin is the other half: it instruments the real app, on a device or a simulator, with its real bridges.

```csharp
#if DEBUG
builder.Services.AddShinyAppDeviceBridgeDevFlow();   // before or after UseAppDeviceBridge
builder.AddMauiDevFlowAgent();
#endif
builder.UseAppDeviceBridge(bridge => ..., webApp => ...);
```

| Tool | |
|---|---|
| `status` | Origin and whether the server is running, app id, debug caller rules, mount paths, bridge count and unsupported bridges, open page event streams, tunnels, the WebView host's state, version, pending update and last update check, whether traffic is recorded, and the events `fire_event` can send |
| `bridges` | Each bridge: supported or not, implementing type, endpoints (method and route), and calls, failures and durations recorded. Filter by `name` |
| `traffic` | Recent requests to the bridge server, newest first. Filter by `bridge`, `kind`, `contains`, `failed`, `limit`; `all` adds the web app's files and the app's own endpoints. Pass `id` for one exchange in full: headers (credentials redacted) and bodies |
| `fire_event` | Sends an event to the page over its event stream (changes app state). Only events registered with `AddEvent`; returns how many page streams were listening |
| `clear` | Empties the plugin's feeds and totals, and hides the requests so far from `traffic` |

The `traffic` stream has one event per request to the bridge server as it completes: kind (`bridge`, `events`
for the page's event stream, `host` for `/_bridge/host` and `/_host`), bridge, matched endpoint, method, path,
query, status, outcome, bridge error code, duration, caller origin (`Device`, `Network`, `Tunnel`) and address,
request and response sizes and content types, and body text.

Outcomes: `ok`; `refused` (401, 403 or 421: the bridge policy or host check turned the caller away, such as a
caller without the WebView's launch session); `not_supported` (501: the native service is missing on this
platform or was not registered); `rejected` (other 4xx, such as a bad request body or an unknown endpoint);
`error` (5xx, or the handler threw). The error code is the bridge's own, from its error response:
`not_supported`, `bridge_failed`, `bad_request` and so on.

The `host` stream has the WebView host's status changes (Starting, CheckingForUpdate, Downloading with progress,
Ready with the version and whether it is the baseline or a download, Failed with the error) and optional updates
installed in the background.

```bash
maui devflow extensions watch org.shiny.bridge traffic
```

MCP tools: `ext_bridge_status`, `ext_bridge_bridges`, `ext_bridge_traffic`, `ext_bridge_fire_event`,
`ext_bridge_clear`, `ext_bridge_traffic_events`, `ext_bridge_host_events`.

## Where traffic comes from

The plugin reads AppDeviceBridge's own `TrafficRecorder`, the one behind `UseTrafficMonitor` and the
`TrafficMonitorPage`, and registers it if the app has not. It sits first in the bridge server's pipeline, ahead
of the caller checks, so a call the bridge policy refuses is recorded too. It keeps the last 300 requests in
memory from the moment the server starts, so calls made before the DevFlow agent connected are in the stream.
Credentials are never kept: the `Authorization`, `Cookie` and `Set-Cookie` headers and the launch `token` query
value are redacted by the recorder itself.

Only the bridge server's paths go into the stream by default. `IncludeAllTraffic` adds the web app's files and
the app's own endpoints on the same server.

### And the Shiny.Net.HttpServer plugin?

AppDeviceBridge runs on Shiny.Net.HttpServer, so the HttpServer plugin's `requests` stream sees `/_bridge/*` too,
and the two work side by side in one app. They answer different questions:

| | HttpServer `requests` | AppDeviceBridge `traffic` |
|---|---|---|
| Scope | Every request on the server | The bridge server's paths (all with `IncludeAllTraffic`) |
| Knows about bridges | No: a path and a route | Bridge name, outcome (`refused`, `not_supported`), the bridge's error code, caller origin |
| Bodies | Never | Text bodies, cut to 2,048 characters (full in `traffic` with an id) |
| Position | Outermost, when registered before the server | Ahead of the bridge server's checks, after the app's own middleware |

Use the HttpServer plugin for "is the server up and is anything reaching it"; use this one for "what did the page
ask the device for, and what came back".

## Firing events

`fire_event` publishes through `WebAppEventHub.Source<T>`, the same path a bridge's native delegate uses (push
received, a geofence crossing, a purchase update). The hub has no way to publish raw JSON to a typed topic, so the
plugin needs to know each event's type. Register the events an agent may fire:

```csharp
builder.Services.AddShinyAppDeviceBridgeDevFlow(o => o
    .AddEvent("push.received", PushJsonContext.Default.PushPayload)   // the bridge's own contract type
    .AddEvent("app.refresh"));                                         // raw JSON, for events the app itself publishes
```

```bash
maui devflow extensions call org.shiny.bridge fire_event '{"name":"push.received","payload":{"title":"Hi"}}'
```

The result says how many page streams were listening; 0 means the page has not subscribed to the event. A raw
JSON event name that nothing has published yet is created by the first `fire_event` as a raw JSON topic for the
rest of the app's run, so don't register a name under `AddEvent(name)` that app code later publishes with a
type.

## Options

```csharp
builder.Services.AddShinyAppDeviceBridgeDevFlow(o =>
{
    o.Capacity = 500;                    // events kept per stream (default 1000)
    o.CaptureBodies = false;             // sizes only (default on)
    o.MaxBodyLength = 4096;              // characters of body per event (default 2048)
    o.IncludeAllTraffic = true;          // also the web app's files and the app's endpoints
    o.ConfigureTraffic = t =>            // the bridge server's TrafficRecorder, shared with UseTrafficMonitor
    {
        t.MaxExchanges = 1000;
        t.RedactRequestBody = ctx => ctx.Request.Path == "/_bridge/auth/login";
    };
});
```

The plugin never registers or starts the bridge server, so it can be added before or after `UseAppDeviceBridge`.
It never switches traffic recording on or off; `status` warns when the app has it off.

## What the plugin can't see

| Gap | Why | Upstream fix (appdevicebridge) |
|---|---|---|
| Events sent to the page | `WebAppEventHub` keeps its topics private and has no hook on publish, so events reaching the page over `/_bridge/events` are not recorded, only the stream's open and close | An `EventPublished` callback (or `ActivitySource`) on `WebAppEventHub`: name, payload, listeners |
| Firing native-source events | Events a bridge maps with `Map` (GPS readings, battery, connectivity) are enumerated per page stream from the native source; there is nothing to publish into | A hub-level publish that reaches mapped topics, for testing |
| Firing without registration | `Source<T>` needs the event's contract type, and topics can't be listed | Topic enumeration with each topic's kind, and a raw-JSON publish (`Publish(name, JsonElement)`) |
| Which events each bridge offers | Same: no topic list | Same topic enumeration, so `bridges` can list events next to endpoints |
| The page's event stream while open | The recorder adds an exchange when the request finishes, so `/_bridge/events` shows up only when it closes; `status` shows how many are open | Part of the `EventPublished` tap: stream opened, topics changed, closed |
| Requests the app's middleware rejects first | The recorder is added when the bridge server composes, after middleware the app added earlier | Register the HttpServer plugin first for those; the HttpServer request-completed observer fixes both |
| Host status before the server exists | The plugin attaches when the HTTP server is created. A MAUI app creates it at startup, before the WebView host starts; a host started earlier shows its current status, not the steps before it | A host-created hook, or `StatusChanged` replaying the current status to new subscribers |
| Native calls with no page (`background.js`) | They run in the host's script engine, not over HTTP | An observer on `IWebAppBackgroundInvoker` |
