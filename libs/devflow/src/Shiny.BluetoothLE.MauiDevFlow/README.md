# Shiny.BluetoothLE.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for
[Shiny.BluetoothLE](https://shinylib.net/client/ble/). While a .NET MAUI app runs, the `maui devflow`
CLI, MCP clients and the DevFlow Inspector can see the Bluetooth adapter, the peripherals the app has used,
every GATT operation with how long it waited for and ran on Shiny's operation queue, and a live feed of
scans, connections, reads, writes and notifications.

```csharp
builder.Services.AddBluetoothLE<MyBleDelegate>();
#if DEBUG
builder.Services.AddShinyBluetoothLEDevFlow(); // after AddBluetoothLE
builder.AddMauiDevFlowAgent();
#endif
```

| Tool | |
|---|---|
| `status` | Access (read, never requested), scanning, the platform manager and whether its native object exists yet, known and connected peripherals, operation totals and what is waiting and running now, and `warnings` when the registration hides part of the app's Bluetooth use |
| `peripherals` | Peripherals the app has scanned, connected to or exchanged data with: state, MTU, last RSSI, advertised services, read/write/notification counts. Filter with `connectedOnly` and `name` |
| `operations` | GATT operations from Shiny's operation queue: totals per Shiny method (`ReadCharacteristic`, `WriteDescriptor`, `ReadRssi`, ...) with average and worst wait and run times, and recent operations with their outcome. Filter with `caller`, `failedOnly`, `limit` |
| `clear` | Forgets peripherals and operations and empties the event feed |

The `events` stream has scans (a device is reported again only every 5 seconds or when its RSSI moves by
10 dBm), connection requests and state changes, characteristic reads, writes and notifications and
descriptor reads and writes with values in hex, MTU, pairing and L2CAP, failures, and the adapter and
peripheral changes Shiny delivers to the app's `IBleDelegate` (`adapter`, `delegateStatus`).

```bash
maui devflow extensions call org.shiny.ble status
maui devflow extensions call org.shiny.ble operations '{"failedOnly":true}'
maui devflow extensions watch org.shiny.ble events
```

MCP tools: `ext_ble_status`, `ext_ble_peripherals`, `ext_ble_operations`, `ext_ble_clear`, `ext_ble_events`.

Values are included in hex, cut at 64 bytes. Turn that off with
`AddShinyBluetoothLEDevFlow(o => o.CaptureValues = false)`; lengths are still shown.

## How it records

Three hooks, each covering what the others can't:

| Hook | Sees | Doesn't see |
|---|---|---|
| A decorator over Shiny's `IOperationQueue` | Every operation Shiny serializes, named by the Shiny method that queued it, with its wait and run time and outcome, on every peripheral, wrapped or not. On Android: `ReadCharacteristic`, `WriteCharacteristic`, `NotifyCharacteristic` (enabling it), `ReadDescriptor`, `WriteDescriptor`, `ReadRssi`. On Apple: `ReadCharacteristic`, `WriteWithResponse`, `WriteWithoutResponse`, `ReadDescriptor`, `WriteDescriptor`, `ReadRssi`, and discovery (`GetNativeService`, `GetNativeCharacteristic`, `GetNativeDescriptors`) | Which peripheral or characteristic, or the value. Scans, connections, incoming notifications, MTU, pairing, L2CAP. Windows registers the queue but doesn't use it in 6.5, so `operations` stays empty there |
| A decorator over `IBleManager`, which hands out recording peripherals | Scans, connection requests and state changes, values read, written and notified, descriptor values, MTU, pairing, L2CAP | Peripherals the app gets from somewhere other than the manager (see below) |
| An extra `IBleDelegate` | Adapter on/off and the peripheral changes Shiny reports to delegates, including background reconnects | Anything, in an app with no delegate of its own (see below) |

The queue decorator is installed whichever way round the calls are made, because Shiny registers its
queue with `TryAdd`. The manager decorator needs `AddBluetoothLE` to come first; called before it,
`status` shows `monitored: false` with a warning. The decorated manager keeps the optional interfaces of
the one it wraps (`INativeBleManager` everywhere, `ICanViewPairedPeripherals` on Windows), and the original
stays owned and disposed by the container.

### Peripherals keep their optional interfaces

A wrapper hides interfaces from `is` checks, which Shiny's `CanRequestMtu()`, `IsPairingRequestsAvailable()`,
`IsL2CapAvailable()` and `GetNativeObject()` rely on. So a peripheral is only wrapped when its optional
interfaces are exactly a set Shiny 6.5 ships, with a wrapper class for each: Android (native, L2CAP, MTU,
pairing), Apple and Linux (native, L2CAP), Windows (native, pairing), and Blazor (none). Any other
peripheral is handed to the app untouched and still tracked for its connection state; `peripherals`
shows it with `wrapped: false` and the reason.

The app gets the same wrapper for a peripheral every time, so reference comparisons between peripherals
from the manager still hold. Code that casts to Shiny's platform `Peripheral` class (for example to reach
the Android `BluetoothGatt`) breaks on a wrapper; use `GetNativeObject()`, or turn wrapping off with
`AddShinyBluetoothLEDevFlow(o => o.WrapPeripherals = false)`. Scans, states and the operation queue are
still recorded then, but values are not.

## What the plugin can't see

- **GATT values on peripherals that don't come from the manager.** The peripheral Shiny passes to
  `IBleDelegate.OnPeripheralStateChanged` is its own, not the wrapper, so reads and writes the app makes
  on it show up only as timings in `operations`. *Upstream fix:* an `ActivitySource` or observer in
  Shiny.BluetoothLE around each GATT operation, with the peripheral, characteristic and value as tags.
  That would also replace both decorators.
- **Which peripheral an operation was for.** `IOperationQueue.Queue(task, ct, caller)` carries only the
  caller name. *Upstream fix:* the same `ActivitySource`, or the peripheral UUID passed to the queue.
- **Adapter changes and background reconnects in an app with no `IBleDelegate`.** On Apple, registering
  any delegate makes Shiny create the central manager with a restore identifier (state restoration), and
  on Windows it starts radio monitoring, so the plugin adds its delegate only to an app that already has
  one. *Upstream fix:* an adapter-state event on `IBleManager` and an observer behind `RunDelegates`
  (the `CoreExtensions.RunDelegates` hook in the plan) that does not count as a delegate.
- **Connections the app makes outside Shiny**, and notifications the OS delivers while the app is not
  running.

The plugin only observes: its one write tool, `clear`, empties its own buffers.
