# Shiny.Health.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for [Shiny.Health](https://github.com/shinyorg/shinyplatform).
While a .NET MAUI app runs, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can see what the
app reads from and writes to HealthKit or Health Connect, read any data type on demand, watch for new
samples, and write samples, so an app on the iOS Simulator or an Android emulator has health data to show.

```csharp
builder.Services.AddHealthIntegration();
#if DEBUG
builder.Services.AddShinyHealthDevFlow();      // after AddHealthIntegration
builder.AddMauiDevFlowAgent();
#endif
```

**Call `AddShinyHealthDevFlow` after `AddHealthIntegration`.** That registers the health service with
`AddSingleton`, so one registered after the plugin replaces its wrapper: the app's own calls are then not
recorded (the tools still work and record their own calls), and `status` warns.

| Tool | |
|---|---|
| `status` | Registered service, store available (Health Connect installed), app calls recorded, running observations, reads, writes, failures |
| `read` | One data type over a range (`from`/`to`, or `hours`; default the last 24 hours), numeric types bucketed by `minutes`, `hours` or `days`, record types as records |
| `write_sample` | Writes a sample: numeric types take `value`; BloodPressure `systolic`/`diastolic`; Workout `workout`, `energyKilocalories`, `distanceMeters`, `title`; Nutrition `name`, `meal` and grams; cycle types `flow`, `protection`, `outcome`, `appearance` (changes health data) |
| `request_permissions` | Shows the system permission sheet for `dataTypes` with `read`, `write` or `readwrite` access and returns what was granted (changes app state) |
| `observe_start` | Watches a data type; each new sample appears in the stream |
| `observe_stop` | Stops one observation, or all |
| `clear` | Empties the plugin's feed and counters |

Data types are the `DataType` names (`StepCount`, `HeartRate`, `Weight`, `BloodPressure`, `SleepDuration`,
`Workout`, `Nutrition`…), case-insensitive, with `steps` and `heart_rate` style spellings accepted.

The `events` stream has one event per health call and observed sample: kind (`read`, `write`, `observed`,
`permissions`, `observe_started`, `observe_stopped`, `observe_failed`), data type, source (`app`, or `devflow`
for the plugin's tools), the range, for reads the count, total and average, for writes and observations the
sample as JSON, duration, outcome and error. Reads are summarized, never listed.

```bash
maui devflow extensions call org.shiny.health request_permissions '{"dataTypes":["StepCount","HeartRate"]}'
maui devflow extensions call org.shiny.health write_sample '{"dataType":"StepCount","value":4200}'
maui devflow extensions watch org.shiny.health events
```

MCP tools: `ext_health_status`, `ext_health_read`, `ext_health_write_sample`, `ext_health_request_permissions`,
`ext_health_observe_start`, `ext_health_observe_stop`, `ext_health_clear`, `ext_health_events`.

## Options

```csharp
builder.Services.AddShinyHealthDevFlow(o =>
{
    o.CaptureAppCalls = false;   // don't wrap the app's IHealthService; only the tools' calls are recorded
    o.CaptureValues = false;     // leave written and observed samples out of events
    o.ObservePollingInterval = TimeSpan.FromSeconds(10);   // Health Connect polling for observe_start
});
```

Written and observed samples are included in events by default, because the point is checking what the app
stores; turn `CaptureValues` off if the data must not leave the app even in a debug build.

## Implementation notes

- The wrapper implements every `IHealthService` member and passes each call through unchanged, including
  failures and cancellation. If the app uses a newer Shiny.Health whose interface has members this build does
  not know, the wrapper cannot load; the plugin then leaves the app's service unwrapped and `status` says why,
  instead of failing the app.
- Shiny.Health.Extensions.AI was not reused: it would add Microsoft.Extensions.AI for tools that are a switch
  over `DataType`, and it has no write or observe tools.
- On plain `net10.0`, `AddHealthIntegration` registers nothing, so these tools answer 409 unless the app
  registers its own `IHealthService`.

## What the plugin can't see

| Gap | Upstream fix (Shiny.Health) |
|---|---|
| Whether permission was granted. Shiny.Health only has `RequestPermissions`, which shows the system sheet; there is nothing to call to check, so `status` cannot report it and a read without permission shows only as an empty result. | A permission-status query (`GetPermissionStatus(DataType, PermissionType)`), returning not determined on iOS for read access, which HealthKit does not disclose. |
| Registration order: the wrapper only sees the app's calls if it is registered after `AddHealthIntegration`. | Register the health service with `TryAdd`, or a decorator hook, so the plugin can come first. |
| What a platform write actually stored (HealthKit converts units, Health Connect may reject a record). Writes are recorded as the app's call and its outcome. | Return the stored record or its id from `Write`. |
