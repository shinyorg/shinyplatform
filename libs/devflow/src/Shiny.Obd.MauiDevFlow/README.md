# Shiny.Obd.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for [Shiny.Obd](https://github.com/shinyorg/shinyplatform).
While a .NET MAUI app runs, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can see every
command the app sends to its OBD-II adapter and the reply, send raw commands, and, with the in-process
emulator, put the app in a virtual car whose values, fault codes and drive an AI agent controls.

```csharp
builder.Services.AddShinyObdBluetoothLE();      // or AddShinyObdWifi / AddShinyObdSerial
#if DEBUG
builder.Services.AddShinyObdDevFlow();          // after the transport
builder.AddMauiDevFlowAgent();
#endif
```

**Call `AddShinyObdDevFlow` after the transport registration.** The transports register with `TryAdd`, so
the plugin wraps whichever transport is registered when it runs. Called first, it records nothing and
`status` reports `recording: false` with a warning.

## A virtual car on a simulator

```csharp
#if DEBUG
builder.Services.AddShinyObdDevFlow(o => o.UseEmulator = true);
#endif
```

`UseEmulator` replaces the app's `IObdTransport` with one that answers in-process from Shiny.Obd.Emulator's
ELM327 responder: no Bluetooth, WiFi or adapter, so the app's own `IObdConnection` connects, detects an ELM327
and reads PIDs on an iOS Simulator or Android emulator. Here the order does not matter: a transport registered
before is removed, and one registered after is not added. `IObdConnection` is registered too if the app has
not. The emulator's state, responder and scenario player are registered the way `AddObdEmulator` registers
them, so an emulator screen in the app (or the app's own `AddObdEmulator`) shares the same car.

```bash
maui devflow extensions call org.shiny.obd set_value '{"parameter":"Engine RPM","value":3200}'
maui devflow extensions call org.shiny.obd set_dtcs '{"stored":["P0301","P0420"]}'
maui devflow extensions call org.shiny.obd start_scenario '{"name":"City driving"}'
```

| Tool | |
|---|---|
| `status` | Emulator or real transport, recording or not, connected, detected adapter, pinned and negotiated protocol, command and failure counts |
| `exchanges` | Recent commands with the reply, duration and outcome, newest first; filter by `contains`, `outcome`, `source` |
| `send_raw` | Sends an AT or OBD command over the app's connection and returns the reply (shares the adapter; `ATZ` resets it, `04` clears codes) |
| `emulator` | The emulated car: vehicle, every parameter with PID, value, unit and range, fault codes, MIL, scenario |
| `set_value` | Sets a parameter by PID (`0C`, `010C`) or name; `raw` overrides the reply bytes; `supported` hides a PID |
| `set_dtcs` | Replaces stored, pending and permanent codes; `milOn`; `engineOff` makes the car answer `UNABLE TO CONNECT` |
| `start_scenario` | Plays a drive (Warm idle, City driving, Busy highway, Mixed commute) into the car five times a second |
| `stop_scenario` | Stops the drive; values stay where it left them |
| `clear` | Empties the plugin's feed and counters |

`send_raw` and the emulator tools are marked destructive. The emulator tools work whenever an
`ObdEmulatorState` is registered (`UseEmulator`, or the app's own `AddObdEmulator`) and answer 409 otherwise.
State changes go through the emulator's `IObdEmulatorDispatcher`, so a bound emulator UI is only touched on
its own thread.

The `exchanges` stream has one event per command as its reply arrives, plus connects and disconnects:
command, reply, duration, outcome and source (`app`, or `devflow` for `send_raw`). The outcome reads the
adapter's in-band answers: `ok`, `no_data`, `unknown_command` (`?`), `bus_error` (`UNABLE TO CONNECT`,
`BUS INIT: ...ERROR`), `empty`, or `error` and `cancelled` when the transport itself failed.

```bash
maui devflow extensions watch org.shiny.obd exchanges
```

MCP tools: `ext_obd_status`, `ext_obd_exchanges`, `ext_obd_send_raw`, `ext_obd_emulator`, `ext_obd_set_value`,
`ext_obd_set_dtcs`, `ext_obd_start_scenario`, `ext_obd_stop_scenario`, `ext_obd_clear`, `ext_obd_exchanges_events`.

## Why the emulator is in this package

The emulator option needs Shiny.Obd.Emulator's `Elm327Responder`, `ObdEmulatorState` and
`DrivingScenarioPlayer` as types, so a package that offers it has to reference Shiny.Obd.Emulator. The
alternatives were a second package (`Shiny.Obd.Emulator.MauiDevFlow`) or reflection to find the emulator when
the app references it; the first doubles the setup for the main reason to use this plugin, and the second
would break under trimming. Shiny.Obd.Emulator is pure managed `net10.0` and brings CommunityToolkit.Mvvm,
Microsoft.Extensions.Logging.Abstractions and Shiny.Net.Discovery; nothing from it runs unless `UseEmulator`
is on. Like every DevFlow plugin, reference this package in debug builds only:

```xml
<PackageReference Include="Shiny.Obd.MauiDevFlow" Condition="'$(Configuration)' == 'Debug'" />
```

## What the plugin can't see

| Gap | Upstream fix (Shiny.Obd) |
|---|---|
| Transports the app builds itself (`new ObdConnection(new BleObdTransport(...))`, a fallback chain) are not in the service collection, so they are not wrapped. | An `IObdTransport` observer (or `ActivitySource`) in `ObdConnection.SendRaw`, independent of how the transport was created. |
| Registration order matters for real transports: the plugin must come after `AddShinyObd*`, because a wrapper registered first would block the real transport's `TryAdd`. | The same observer hook removes the need to replace the transport registration. |
| Commands are recorded at the transport, so a typed `Execute<T>` shows as its raw command and reply, not the decoded value or the `ObdException` the parser raised. | The observer hook in `ObdConnection.Execute` could report the command type and parsed result. |
| `DetectedAdapter` includes the `ATI` echo (`ATI\rELM327 v1.5`) because the connection identifies the adapter before turning echo off. | Strip the echoed command when parsing `ATI`. |
