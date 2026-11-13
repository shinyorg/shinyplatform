# Shiny DevFlow plugins

[DevFlow](https://github.com/dotnet/maui-labs) plugins for Shiny libraries. Each plugin lets the
`maui devflow` CLI, MCP clients (AI agents) and the DevFlow Inspector see what a library is doing inside a
running .NET MAUI app, and some let an agent simulate input a simulator can't produce.

> **Preview.** These build against `Microsoft.Maui.DevFlow.Extensibility` from
> [dotnet/maui-labs#782](https://github.com/dotnet/maui-labs/pull/782), which is not on nuget.org yet.

| Package | DevFlow namespace | What you get |
|---|---|---|
| `Shiny.Mediator.MauiDevFlow` | `org.shiny.mediator` | Every request, command, event and stream with handler, duration, outcome and cache state; registered handlers |
| `Shiny.Net.HttpServer.MauiDevFlow` | `org.shiny.httpserver` | Inbound requests, routes with their policies, WebSockets, server lifecycle; restart |
| `Shiny.Speech.MauiDevFlow` | `org.shiny.speech` | Recognition and speech events; **simulated speech input** so an agent can talk to the app on a simulator |
| `Shiny.AiConversation.MauiDevFlow` | `org.shiny.ai` | Sessions, turns, tool calls, model requests with tokens, voice state; send a message |
| `Shiny.Jobs.MauiDevFlow` | `org.shiny.jobs` | Registered jobs and conditions; run a job now |
| `Shiny.Notifications.MauiDevFlow` | `org.shiny.notifications` | Pending notifications, channels, sends, taps; send a test notification |
| `Shiny.Push.MauiDevFlow` | `org.shiny.push` | Token, tags, received pushes; **simulate a push** without FCM or APNs |
| `Shiny.BluetoothLE.MauiDevFlow` | `org.shiny.ble` | Adapter, peripherals, scans, connections, every GATT operation with timing |
| `Shiny.Locations.MauiDevFlow` | `org.shiny.locations` | GPS listener and readings, motion, geofences; **simulate a reading or a geofence crossing** |
| `Shiny.Net.Http.MauiDevFlow` | `org.shiny.transfers` | Background transfers with progress and speed; cancel, pause, resume, queue a test download |
| `Shiny.Data.Sync.MauiDevFlow` | `org.shiny.sync` | Outbox, endpoints and cursors, sync activity and conflicts; pull now |
| `Shiny.Maui.Shell.MauiDevFlow` | `org.shiny.shell` | Navigation stack with ViewModels, routes, a navigation feed; navigate with arguments; answer dialogs |
| `Shiny.Maui.Controls.MauiDevFlow` | `org.shiny.controls` | **Inject a scanned barcode**, image cache, toasts |
| `Shiny.DocumentDb.MauiDevFlow` | `org.shiny.documentdb` | Collections, queries, every read and write with timing |
| `Shiny.Obd.MauiDevFlow` | `org.shiny.obd` | Every adapter command and reply; an **in-process emulated car** to drive on a simulator |
| `Shiny.Health.MauiDevFlow` | `org.shiny.health` | Read samples, **write test samples**, observe changes |
| `Shiny.AppDeviceBridge.MauiDevFlow` | `org.shiny.bridge` | Every web app call to the native bridges, the WebView host, firing events to the page |
| `Shiny.FileSystem.MauiDevFlow` | `org.shiny.files` | **Browse, read, write, move and delete** files in the app's data, cache, documents and temp folders |
| `Shiny.Sqlite.MauiDevFlow` | `org.shiny.sqlite` | Find the app's SQLite databases; schema, paged rows, **select, insert, update, delete and SQL** against the live file without locking the app out |

The full scope, including the plugins still to come, is in [docs/plan.md](docs/plan.md). What's left to
do is tracked in [docs/roadmap.md](docs/roadmap.md).

## Use a plugin

Add the package and one line in a debug build. The DevFlow agent finds the plugin in the app's services:

```csharp
#if DEBUG
builder.Services.AddShinyMediatorDevFlow();
builder.AddMauiDevFlowAgent();
#endif
```

```bash
maui devflow extensions list
maui devflow extensions watch org.shiny.mediator pipeline
maui devflow extensions call org.shiny.mediator messages '{"kind":"request"}'
```

MCP clients see each tool as `ext_{prefix}_{tool}`, e.g. `ext_mediator_messages`.

## Build

```bash
# Once, and again whenever the maui-labs branch changes: packs the DevFlow packages into artifacts/feed
eng/pack-maui-devflow.sh ../maui-labs

dotnet test devflow.slnx
```

## Layout

- `src/Shiny.{Library}.MauiDevFlow`: one plugin package per library family.
- `src/Shared`: helpers compiled into every plugin.
- `tests/`: each plugin runs inside a real DevFlow agent and is read back with `AgentClient`.
