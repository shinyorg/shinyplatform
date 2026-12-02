# Shiny DevFlow plugins: where we are and what's left

Status on 31 Oct 2026. [plan.md](plan.md) has the decisions, the build pattern, the per-plugin tool
lists and what each wave found. This page tracks what remains.

## Where we are

- **Built:** all 17 planned plugins, wave 1 (7) and wave 2 (10). Each has tests that run it inside a real
  `DevFlowAgentService`, and a README listing what it can't see.
- **Checked live:** on Mac Catalyst only, with `samples/DevFlowPlayground`. The playground registers 10 of the
  17 plugins, and all 10 load as `ready`. Wave 1's six (all but Push) were driven through the CLI and
  `mcp-serve`; from wave 2, DocumentDb, Obd, Transfers and Locations (GPS only). Push, Shell, Controls,
  Health, BluetoothLE, Data.Sync and AppDeviceBridge are not in the playground yet.
- **Shipped:** no. The packages build against `Microsoft.Maui.DevFlow.Extensibility` from
  [dotnet/maui-labs#782](https://github.com/dotnet/maui-labs/pull/782), which is still open, and exist
  only in the local `artifacts/feed` (`0.1.0-dev` DevFlow, `1.0.0-preview.1` plugins).
- **Hosts:** the `maui devflow` CLI, MCP and the DevFlow Inspector show plugins today. MAUI Sherpa
  support is proposed in [Redth/MAUI.Sherpa#288](https://github.com/Redth/MAUI.Sherpa/issues/288).
- **In progress:** a card-based redesign of the playground's `MainPage.cs`, one card per plugin
  (uncommitted).

## What's left

### 1. Ship

- [ ] Get dotnet/maui-labs#782 merged and `Microsoft.Maui.DevFlow.Extensibility` published to nuget.org.
- [ ] Switch `Directory.Packages.props` from the local feed to the published DevFlow version, and drop
  `eng/pack-maui-devflow.sh` from the normal build.
- [ ] Add CI: build, `dotnet test devflow.slnx`, pack. This repo has no workflows yet.
- [ ] Publish the 17 packages, as previews first. Decide whether they version with DevFlow, with each
  library, or on their own. Decorator plugins break with `TypeLoadException` when the wrapped interface
  grows, so a plugin release has to follow each library release (see "What wave 2 found").
- [ ] Commit the playground redesign.

### 2. Check every plugin live

- [ ] Add the seven missing plugins to the playground: Push, Shell (needs a Shell app), Controls and
  Health (iOS and Android only, since neither has a Mac Catalyst asset), BluetoothLE, Data.Sync (with a
  small sync endpoint on the in-app HTTP server), AppDeviceBridge.
- [ ] Run the playground on iOS and Android as well as Mac Catalyst.

On Mac Catalyst, iOS (simulator and device) and Android (emulator and device):

| Plugin | Mac Catalyst | iOS | Android | Needs |
|---|---|---|---|---|
| Mediator, HttpServer, Speech, AiConversation, Jobs | done | | | |
| Notifications | partly (access denied) | | | A signed build to send for real |
| Push | | | | APNs and FCM entitlements; `simulate_push` works without them |
| DocumentDb, Obd (emulator), Transfers | done | | | |
| Locations | GPS readings only | | | Location permission (signed build) for geofences |
| Shell | | | | Real Shell navigation; can't run headless |
| Controls | n/a (no Catalyst asset) | | | Camera device for a real scan alongside `inject_barcode` |
| Health | n/a (no Catalyst asset) | | | HealthKit entitlement; Health Connect on Android |
| BluetoothLE | | | | A real peripheral (only the maui-labs sample was checked) |
| Data.Sync | | | | A sync server |
| AppDeviceBridge | | | | The bridge web app |

Record each result in plan.md's Verification section.

### 3. Upstream hooks

Each Shiny library needs the observer, `ActivitySource` or injection hook listed in plan.md's
"Upstream changes" table. Until those land, the plugins rely on decorators and interceptors, and some
have gaps: Jobs can't see runs the OS schedules, DocumentDb shows no collections for `:memory:`, the
HttpServer plugin has to be registered first.

- [ ] Open an issue or PR per repo from that table: shiny, speech, httpserver, mediator, mauishell,
  controls, DocumentDb, obd, Health, appdevicebridge.
- [ ] As each hook ships, move the plugin onto it, remove the workaround, and update its README.
- [ ] Once a library has its hooks, decide whether its plugin moves into that library's repo.

### 4. Shiny bugs found along the way

- [ ] Data.Sync: in `HttpClientDataSyncProcess` a retry scheduled for later never runs unless something
  else restarts the outbox loop.
- [ ] Core: on plain .NET (macOS, Windows), `AddBattery` registers nothing, but `JobManager` needs
  `IBattery`.

### 5. DevFlow follow-ups

- [ ] The MCP server sends one `tools/list_changed` per changed tool. Batch them with
  ModelContextProtocol 2.0's `DeferChangedEvents()`.
- [ ] Plugin metadata for richer hosts, needed by the Sherpa proposal (#288) and useful to the DevFlow
  Inspector: optional `surfaces` (`app`, `device`), declarative `views` with a `viewsVersion`, serving a
  plugin's embedded web UI under `/api/v1/ext/{namespace}/ui/`, and a device identifier in the agent's
  registration or status.
- [ ] Once that lands, give the device-centric plugins (Locations, BluetoothLE, Obd, Health, Push,
  Notifications) declarative views, starting with Locations or BluetoothLE.

### 6. More plugins

Later, in rough order of value: BLE Hosting, Beacons, Actors, UniversalHubs, Music (re-host its AI
tools), LiveActivities, AppFunctions, InAppPurchases (restore only). Build each the same way, with its
upstream needs listed in plan.md.

Not planned: Stores, Reactive, DI, serverpush, Calendar, Contacts, Biometrics, NFC.
