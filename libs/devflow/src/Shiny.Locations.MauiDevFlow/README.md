# Shiny.Locations.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for Shiny GPS, motion activity and geofencing
([Shiny.Gps](https://shinylib.net/client/locations/gps/), [Shiny.Geofencing](https://shinylib.net/client/locations/geofencing/),
or the `Shiny.Locations` meta-package). While a .NET MAUI app runs, the `maui devflow` CLI, MCP clients and
the DevFlow Inspector can see location permission, the GPS listener, recent readings and the monitored
regions with their state, and can deliver simulated GPS readings and geofence crossings straight to the
app's own Shiny delegates. That last part lets an AI agent test location handling on a simulator.

```csharp
#if DEBUG
builder.Services.AddShinyLocationsDevFlow();
builder.AddMauiDevFlowAgent();
#endif
```

One package covers all three, in any registration order. `Shiny.Gps` and `Shiny.Geofencing` are separate
packages that each depend only on `Shiny.Core`; the plugin references both and resolves every service
optionally, so an app that uses only GPS or only geofencing gets the tools that apply and a clear `409`
from the rest.

| Tool | |
|---|---|
| `status` | For each of GPS, motion and geofencing the app registered: the manager, permission (read, never requested; GPS foreground and background), the running GPS listener (background mode, precise accuracy, auto-restart), the last real reading and motion activity, the monitored region count, and the app's delegates the simulate tools call |
| `regions` | Monitored regions: center, radius, single use, notify on entry and exit, dwell time, the last transition the plugin saw, and the current state from `IGeofenceManager.RequestState` (skip with `requestState=false`; `timeoutSeconds` per region, default 5) |
| `readings` | Recent GPS readings and motion activity, newest first; `source` = `real` or `simulated`, `limit` |
| `stop_listener` | Stops the GPS listener, and with `motion=true` the motion listener (changes app state) |
| `simulate_reading` | Calls the app's `IGpsDelegate`s with a reading built from `lat`, `lng`, `accuracy`, `speed`, `heading`, `altitude` (changes app state) |
| `simulate_geofence` | Calls the app's `IGeofenceDelegate`s with `entered`, `exited` or `dwelling` for a monitored `region` (changes app state) |
| `stop_monitoring` | Stops monitoring one `region`, or `all=true` (changes app state) |
| `clear` | Empties the plugin's readings, last transitions and event feed |

The `events` stream has GPS readings, motion changes and geofence transitions, each marked
`simulated: true` or `false` with its `source` (`event`, `delegate` or `plugin`), plus `listenerStopped`
and `monitoringStopped`. Simulations list the delegates called and any exception they threw.

```bash
maui devflow extensions call org.shiny.locations simulate_reading '{"lat":43.6532,"lng":-79.3832,"speed":1.4}'
maui devflow extensions call org.shiny.locations simulate_geofence '{"region":"office","state":"entered"}'
maui devflow extensions watch org.shiny.locations events
```

MCP tools: `ext_locations_status`, `ext_locations_regions`, `ext_locations_readings`,
`ext_locations_stop_listener`, `ext_locations_simulate_reading`, `ext_locations_simulate_geofence`,
`ext_locations_stop_monitoring`, `ext_locations_clear`, `ext_locations_events`.

## How it records

- **GPS**: an extra `IGpsDelegate`, plus a subscription to `IGpsManager.GpsReadingReceived` when the agent
  starts. Both are needed: on Android, Shiny calls GPS delegates only while the realtime foreground
  service runs, while the event is raised for every reading on every platform; the delegate catches
  readings from a background launch before the agent starts. Shiny passes the same reading object to
  both, so each reading is recorded once.
- **Motion activity**: an extra `IMotionActivityDelegate`, plus the `MotionActivityReadingReceived` event.
- **Geofencing**: an extra `IGeofenceDelegate`.

Shiny resolves delegates with `GetServices` and calls every one, so the app's own delegates still run.
None of Shiny's GPS, motion or geofence managers change behavior when a delegate is added.

`status` never calls `GetLastReading` on either manager: on a device that can prompt for permission.
It shows the last reading the plugin saw instead.

## Simulation, and DevFlow's own location tools

DevFlow can already change the location the OS reports: `maui apple simulator location set <udid> <lat> <lng>`
(and `run` with a GPX route) on an iOS simulator, or `adb emu geo fix` on an Android emulator, while the
`maui_geolocation` MCP tool reads the current location through MAUI Essentials. Those go through the OS,
so they exercise everything, Shiny's managers included, but they need a GPS listener running, and a
geofence crossing then depends on the OS noticing it (slow and unreliable on simulators, and never for
background-only apps that aren't running).

This plugin goes straight to Shiny's delegates instead: instant, deterministic, on any simulator or
device, with no listener or OS geofence needed. The cost is what it skips:

- **`simulate_reading`** calls the app's `IGpsDelegate`s only. `IGpsManager.GpsReadingReceived` is not
  raised (only the manager can raise it), so foreground code that listens to the event, or awaits
  `GetCurrentPosition()` (which waits on it), sees nothing; use the OS location tools for that. The manager's last reading is not
  changed. Delegates derived from `GpsDelegate` still apply their own minimum distance and time filters.
- **`simulate_geofence`** calls the app's `IGeofenceDelegate`s only. Shiny's handling around them is
  bypassed: a single-use region is not removed after the transition, entering a region with a dwell time
  starts no dwell timer (simulate `dwelling` yourself), and the OS's own region state is not changed, so
  `regions` still reports the real `state` next to the simulated `lastTransition`. A transition the region
  would not report (`notifyOnEntry: false`, or `dwelling` without a dwell time) is refused unless
  `force=true`.

## What the plugin can't see

- **Readings the OS has but Shiny filters or drops** before calling delegates or raising the event, and
  why a reading was dropped. *Upstream fix:* an `ActivitySource` or observer in Shiny's GPS managers
  (the "internal GPS and geofence injection" item in the plan's upstream list would cover both).
- **Faithful injection.** Simulated readings can't raise `GpsReadingReceived`, and simulated crossings
  skip single-use removal and dwell tracking, because Shiny exposes no way to feed a reading or crossing
  into its managers. *Upstream fix:* an injection API on the GPS and geofence managers (for example
  `InjectReading(GpsReading)` and `InjectTransition(region, state)`) that runs Shiny's own pipeline:
  event, delegates, single use, dwell.
- **Dwell timers in progress and single-use removals.** `GeofenceDwellTracker` is internal. *Upstream fix:*
  the same observer reporting dwell timers starting, firing and cancelling.
- **Motion activity history.** `GetLastReading` can prompt on iOS, so only readings seen since startup are
  shown.
