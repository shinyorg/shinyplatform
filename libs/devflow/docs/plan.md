# Shiny DevFlow plugins: plan

DevFlow plugins for the Shiny libraries that run inside .NET MAUI apps. Each plugin gives the
`maui devflow` CLI, MCP clients (AI agents) and the DevFlow Inspector a view into what a library is doing
in a running app, and some let an agent simulate input that a simulator cannot produce.

The plugin model is `Microsoft.Maui.DevFlow.Extensibility`, added in
[dotnet/maui-labs#782](https://github.com/dotnet/maui-labs/pull/782).

## Decisions

| Question | Decision |
|---|---|
| Where the plugins live | This repo (`devflow`), for now. They may move into each library later, once the library has the hooks they need. |
| Package names | `Shiny.{Library}.MauiDevFlow`, e.g. `Shiny.Mediator.MauiDevFlow`. One package per library family. |
| DevFlow namespaces | `org.shiny.{area}`, with a short MCP tool prefix (`ext_mediator_*`). |
| Registration | One call per plugin, `services.AddShiny{Library}DevFlow()`. It installs the capture (middleware, decorator, extra delegate) and registers the plugin with `AddDevFlowExtension<T>()`; the agent picks it up from the app's services. The DevFlow side of this was added to #782. |
| DevFlow packages | Not on nuget.org until #782 ships. `eng/pack-maui-devflow.sh` packs them from a local maui-labs checkout into `artifacts/feed`. |
| Shared code | `src/Shared/*.cs` is compiled into every plugin, so plugins depend only on Extensibility and their library. |

## How every plugin is built

1. **A recorder** registered as a singleton from app startup. It owns the `DevFlowEventStream` and any
   totals, so events raised before the agent starts (including Apple background launches) are kept.
2. **A capture hook** installed by the registration call: Mediator middleware, an HttpServer middleware,
   a Shiny delegate, a service decorator. Where the library already has public events or an
   `ActivitySource`, the plugin subscribes in `StartAsync` instead.
3. **The `DevFlowExtension`**: `status` first, then read tools, then a few clearly marked test actions,
   then the stream. A `clear` tool empties the plugin's own buffers.
4. **Tests** that run the plugin inside a real `DevFlowAgentService` with the library's real or fake
   services, registered only through `AddShiny{Library}DevFlow()`, and read it back with `AgentClient`
   the way the CLI and MCP server do (`tests/Shared/PluginHost.cs`).

Rules:
- Report what the library does; don't change its behavior. Write tools that change app state are marked
  `Destructive`. Purchases, deleting user data and similar actions are never exposed.
- Tool descriptions are written for an AI agent: what it returns and when to use it.
- Never throw out of a capture hook. A recorder failure must not break the app's call.
- Payload capture (messages, request bodies) is on by default, cut to a size limit, with an option to
  turn it off.

## Wave 1

No upstream library changes needed.

### Shiny.Mediator.MauiDevFlow (`org.shiny.mediator`, `mediator`): done
- Capture: open-generic request, command, event and stream middleware at `[MiddlewareOrder(int.MinValue)]`
  (outermost).
- Tools: `status`, `messages` (totals per message type), `handlers` (handlers and middleware from the
  service collection), `flush_stores` (destructive), `clear`.
- Stream `pipeline`: kind, message, handler, duration, outcome, cache hit or miss, offline, items for
  streams, error, message JSON, context and parent ids.

### Shiny.Net.HttpServer.MauiDevFlow (`org.shiny.httpserver`, `http`): done
- Capture: an `IHttpMiddleware` added through `ShinyHttpServerBuilder`, plus the server's public
  `StateTransitioned` and `NetworkAddressesChanged` events.
- Tools: `status` (state, last state change, listen URLs, active connections, options), `routes` (method,
  template, metadata), `websockets` (when the app registered the registry), `local_network`
  (`LocalNetworkAccess.Check()` on mobile), `restart` (destructive), `clear`.
- Streams `requests` (method, path, route, status, duration, remote IP, user, sizes) and `lifecycle`.
- Known gap: middleware added after the app's own `Configure` does not see requests that auth, CORS, rate
  limiting or IP filtering reject. Document that the plugin call must come first; fixed fully by the
  upstream request-completed observer below.

### Shiny.Speech.MauiDevFlow (`org.shiny.speech`, `speech`): done
- Capture: decorators over `ISpeechToTextService` and `ITextToSpeechService` (both registered with
  `TryAdd`), optionally the `IAudioPlayer`.
- Tools: `status` (support, permission, listening, speaking), `voices`, `speak`, `stop`, and the
  simulation tools `simulate_speech` (partial or final text) and `simulate_keyword`. Simulation mode makes
  `Start`/`Stop` no-ops so a simulator without a recognizer still runs the app's flow.
- Stream `events`: results, keywords, errors, text-to-speech start and end, throttled audio levels.

### Shiny.AiConversation.MauiDevFlow (`org.shiny.ai`, `ai`): done
- Capture: an `ISessionInterceptor` to track live sessions and turns; a `DelegatingChatClient` around
  the `IChatClient` for raw request timing and usage; `IVoiceConversation.GetEvents()` when voice is
  registered.
- Tools: `status` (voice state and options), `sessions` (state, usage, context pressure, pending
  questions), `messages` (history of a session), `send` (destructive), `interrupt`, `push_to_talk`,
  `stop_speaking`.
- Streams `turns` (turn start, tool calls with arguments and results, completion, failures, usage) and
  `voice` (state changes, transcripts, interruptions, latency).
- Uses the Speech plugin's simulated input for voice testing on a simulator.

### Shiny.Jobs.MauiDevFlow (`org.shiny.jobs`, `jobs`): done
- Capture: none needed for state. Run history needs an upstream hook; until then the plugin records runs
  it starts itself.
- Tools: `status` (access, running), `jobs` (registrations and their conditions), `run` and `run_all`
  (destructive).

### Shiny.Notifications.MauiDevFlow (`org.shiny.notifications`, `notifications`): done
- Capture: an extra `INotificationDelegate` for taps and actions.
- Tools: `status` (access, badge), `pending`, `channels`, `send_test` and `cancel` (destructive).
- Stream `events`: entries from notification taps and actions.

### Shiny.Push.MauiDevFlow (`org.shiny.push`, `push`): done
- Capture: an extra `IPushDelegate`.
- Tools: `status` (access, token, native token, tags), `simulate_push` (calls the app's push delegates
  with a test payload; destructive).
- Stream `events`: received, entry, new token, unregistered.

## Wave 2: done

All ten packages are built and tested (165 tests). Each README lists what its plugin can't see.

| Package | Main tools and streams | Upstream need |
|---|---|---|
| Shiny.Maui.Shell.MauiDevFlow | Current route and ViewModels, routes, typed navigation, navigation stream | Generated route provider; dialog tracking |
| Shiny.Maui.Controls.MauiDevFlow | Inject a barcode, image cache, toasts | `FrameAnalyzer.InjectResult` for XAML `CameraView` |
| Shiny.BluetoothLE.MauiDevFlow | Port of the maui-labs sample, tracing through `IOperationQueue` | GATT `ActivitySource`, adapter-state event |
| Shiny.Locations.MauiDevFlow | GPS listener and readings, geofences, simulate a crossing | Faithful GPS and geofence injection |
| Shiny.Net.Http.MauiDevFlow | Transfers, progress stream, cancel/pause | Transfer observer; events for no-network pause and `CancelAll` |
| Shiny.Data.Sync.MauiDevFlow | Pending operations, sync activity stream | Sync observer; conflict resolution on the event |
| Shiny.DocumentDb.MauiDevFlow | Collections, query, writes stream via `ActivityListener` | List-collections API |
| Shiny.Obd.MauiDevFlow | Command stream, in-process emulator transport | Observer in `ObdConnection` |
| Shiny.Health.MauiDevFlow | Read and write samples | Permission-status query |
| Shiny.AppDeviceBridge.MauiDevFlow | Bridge traffic, fire events to the web app | `EventPublished` tap |

Later: Actors, Music (re-host its AI tools), Beacons, LiveActivities, InAppPurchases (restore only),
AppFunctions, BLE Hosting, UniversalHubs. Not planned: Stores, Reactive, DI, serverpush, Calendar,
Contacts, Biometrics, NFC.

## Storage plugins: done

Two plugins that don't watch a Shiny library but the app's own storage, in place of the file management
and SQLite browser in [dotnet/maui-labs#487](https://github.com/dotnet/maui-labs/pull/487), so they can
ship without changes to the DevFlow agent. Both find the app's folders the same way (`src/Shared/AppFolders.cs`):
.NET MAUI's `FileSystem` read by name when the app has it, the platform's conventions otherwise, and the
app's own additions from the options.

| Package | Main tools and streams | Notes |
|---|---|---|
| Shiny.FileSystem.MauiDevFlow (`org.shiny.files`, `files`) | `folders`, `list`, `find`, `info`, `read`, `write`, `mkdir`, `delete`, `move`, `copy` | Paths stay inside the folders; reads share the file with the app; whole-file writes are staged and moved over |
| Shiny.Sqlite.MauiDevFlow (`org.shiny.sqlite`, `sqlite`) | `status`, `databases`, `schema`, `rows`, `query`, `execute`, `insert`, `update`, `delete`; `statements` stream | `Microsoft.Data.Sqlite.Core` over the app's SQLitePCLRaw provider; a connection per call, read-only for reads, `BEGIN IMMEDIATE` with a busy timeout for writes |

Not in either, compared with #487: streamed (non-base64) transfers of large files, because a plugin's
request and response bodies are strings or byte arrays held in memory; and cursor paging, since `rows`
pages by offset.

### What wave 2 found

- **Data.Sync**: an extra delegate would decide the app's conflicts (the first `OnConflict` answer wins),
  so the plugin uses the manager's `Activity` event instead. **Shiny bug**: in `HttpClientDataSyncProcess`
  a retry that is scheduled for later never runs unless something else restarts the outbox loop.
- **Shell**: `INavigator.Navigating` and `Navigated` fire only for navigation Shiny performs, not tab,
  flyout or back navigation, so the plugin adds an interceptor; in an app with no interceptors of its own,
  that makes Shiny run its interceptor pipeline. Real Shell navigation can't run headless.
- **Controls**: no fake camera; simulated scans go through an `IMediaService` wrapper. Shiny.Maui.Controls
  has no Mac Catalyst asset.
- **BluetoothLE**: registering any `IBleDelegate` turns on Apple state restoration and Windows radio
  monitoring, so the plugin adds its delegate only when the app has one.
- **Health and Obd**: must be registered after the library, which registers with `AddSingleton`.
- **DocumentDb**: listing collections needs a second connection (so `:memory:` shows nothing); JSON-lane
  query spans carry the CLR type name.
- **Decorators and interface growth**: a plugin that wraps a service breaks with `TypeLoadException` when
  the interface gains members in a newer library release (seen with the toaster in the controls repo).
  Ship plugin updates with library releases.

### What wave 1 found

Gaps the public APIs leave, now confirmed in code. Each is listed with its fix under Upstream changes.

- **HttpServer**: middleware runs in registration order, so the plugin must be registered before the
  app's own middleware or it misses rejected requests (its `status` tool warns). The status an app
  `IExceptionHandler` writes after a handler throws is not visible.
- **AiConversation**: must be registered after `AddShinyAiConversation`, because the chat client provider
  is added with `TryAdd`. Model requests don't know their session. Sessions have no disposal signal.
- **Jobs**: runs scheduled by the OS are not visible; only runs started from DevFlow are recorded.
- **Notifications**: sends Shiny makes internally (Android alarms, repeats, geofence triggers) are not
  visible. On Android, an app with no notification delegate of its own now gets taps processed.
- **Push**: simulated pushes reach delegates as a plain `PushNotification`, not the platform subclasses.
- **Shiny bug**: on plain .NET (macOS, Windows), `AddBattery` registers nothing but `JobManager` needs
  `IBattery`.

## Upstream changes

DevFlow-neutral hooks that fill the gaps above. Prefer an `ActivitySource`, `Meter` or plain observer
interface, so OpenTelemetry and tests benefit too.

| Repo | Change |
|---|---|
| maui-labs | ~~Agent activates plugins registered in DI~~ (done in #782) |
| shiny | Observer or `ActivitySource` in `CoreExtensions.RunDelegates`; job-run hook next to `AbstractJobManager.LogJob`; notification-sent event; `InjectReading`/`InjectTransition` on the location managers; GATT `ActivitySource`; transfer and sync observers; fix the Data.Sync scheduled-retry stall; register `IBattery` on plain .NET |
| speech | Session registry or "opened" event, and a disposal signal; session and turn ids in `ChatOptions.AdditionalProperties`; a decorator hook for the chat client provider; text-to-speech start and end events; shippable simulated speech-to-text; public accessor for a turn's tools |
| httpserver | Request-completed observer independent of middleware order (also sees the final status after exception handlers); named middleware |
| mediator | Key enumeration on `ICacheService` and `IOfflineService` |
| mauishell | Observer on `NavigationInterceptorPipeline`; `IGeneratedRouteProvider`; dialog presenter hook |
| controls | `FrameAnalyzer.InjectResult`; optional `ICameraFrameSource`; image load observer |
| DocumentDb | List collections and types on the store's connection; type name and row count on spans |
| obd | Observer or `ActivitySource` in `ObdConnection` |
| Health | Permission-status query; register with `TryAdd` |
| appdevicebridge, actors, universalhubs | `EventPublished` tap; actor activation snapshot; hub registry and invocation observer |

## Verification

Wave 1, checked on 31 Oct 2026 on Mac Catalyst with `samples/DevFlowPlayground`:
- All six plugins in the app load as `ready`. `maui devflow mcp-serve` publishes their 47 tools as
  `ext_*` with the right read-only hints, and calls return live data.
- Mediator: requests, the command and failures with their errors, totals per message.
- HttpServer: requests with routes and a 500 with its exception; lifecycle. It also diagnosed the
  playground's own bug: the server never started, because MAUI doesn't run `IHostedService`.
- Speech: simulation mode, simulated partial and final results reaching the app's handler, real
  text-to-speech through `speak`.
- AiConversation: a turn with a tool call, model requests with tokens, `send` from the CLI.
- Jobs: `run` with duration. Notifications: access shown as denied (unsigned debug app), `send_test`.
- Not checked live: Push (needs APNs entitlements), Android and iOS.

Wave 2, same app: all ten plugins in it load as `ready`.
- DocumentDb: the app's insert and count with timing, `collections`, `query` returning the document.
- Obd (emulator): the app connects and reads 700 rpm; `set_value` to 3200 and the app reads 3200.
- Transfers: `queue_test` against the app's own server: queued, progress, completed, and the app's
  delegate notified.
- Locations: `simulate_reading` reaches the app's `IGpsDelegate`. Geofence monitoring needs location
  permission, which the unsigned app doesn't have, so `simulate_geofence` was only checked refusing an
  unknown region.
- Not checked live: Shell, Controls (no Catalyst asset), Health (no Catalyst asset), BluetoothLE (the
  maui-labs sample was checked with real Bluetooth earlier), Data.Sync, AppDeviceBridge.

Found in maui-labs while doing this, and fixed in #782: `extensions call` crashed instead of reporting a
held mutation lease, and a plugin's error message was lost on the way to the CLI and MCP clients. Noted for later: the MCP server announces each changed tool with its own
`tools/list_changed`; ModelContextProtocol 2.0's `DeferChangedEvents()` will batch them.

To repeat:

- Unit: every plugin's tests pass with `dotnet test devflow.slnx`.
- Live: the playground MAUI app (`samples/DevFlowPlayground`), checked with
  `maui devflow extensions list`, `call` and `watch`, and through `maui devflow mcp-serve` (`ext_*` tools).
