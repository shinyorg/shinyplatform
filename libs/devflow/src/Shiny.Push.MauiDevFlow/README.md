# Shiny.Push.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for [Shiny.Push](https://shinylib.net/client/push/).
While a .NET MAUI app runs, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can see the
app's push permission, tokens and tags, follow every push event, and deliver simulated pushes to the
app's own push delegates. That last part lets an AI agent test push handling on a simulator, with no
FCM or APNs setup and no backend.

```csharp
#if DEBUG
builder.Services.AddShinyPushDevFlow();
builder.AddMauiDevFlowAgent();
#endif
```

| Tool | |
|---|---|
| `status` | Permission (checked, never requested), registration token, native token, tags when the provider supports them, the app's push delegates |
| `simulate_push` | Calls the app's delegates with a test push built from `title`, `message`, `imageUri` and `data`: `OnReceived`, then `OnEntry` with `tapped=true` (changes app state) |
| `simulate_token` | Calls `OnNewToken` on the app's delegates with `token`, or a generated one (changes app state) |
| `unregister` | Unregisters from push through `IPushManager.UnRegister` (changes app state) |
| `clear` | Empties the plugin's event feed |

The `events` stream has one event per push received, notification tapped (`entry`), new token and
unregistration. Simulations appear with `simulated: true`, the delegates called, and any exception they
threw.

```bash
maui devflow extensions call org.shiny.push simulate_push '{"title":"Order shipped","data":{"orderId":"A-1"},"tapped":true}'
maui devflow extensions watch org.shiny.push events
```

MCP tools: `ext_push_status`, `ext_push_simulate_push`, `ext_push_simulate_token`, `ext_push_unregister`,
`ext_push_clear`, `ext_push_events`.

Push data is included as JSON, cut to 2,048 characters. Turn that off with
`AddShinyPushDevFlow(o => o.CaptureData = false)`.

## How it works

The plugin registers an extra `IPushDelegate`. Shiny calls every registered delegate, so the app's own
delegates still run, and the plugin's delegate implements no platform interface such as
`IApplePushDelegate`, so it never changes how a push is presented. The simulate tools call the app's
delegates directly, concurrently as Shiny does, without the plugin's own.

## Simulation limits

- Delegates receive a plain `PushNotification`, never the platform subclass (`AndroidPushNotification`,
  `ApplePushNotification`), which wraps a native message that can't be built outside a real push. Code
  behind `if (push is AndroidPushNotification android)` doesn't run in a simulation.
- Nothing is shown in the notification tray. `tapped=true` calls `OnEntry` as if the user tapped one.
- `simulate_token` only calls the delegates. `IPushManager.RegistrationToken` keeps its real value.
- `unregister` is real: the app stops receiving pushes until it requests access again.
