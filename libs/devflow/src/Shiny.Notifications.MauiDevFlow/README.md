# Shiny.Notifications.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for
[Shiny.Notifications](https://shinylib.net/client/notifications/). While a .NET MAUI app runs, the
`maui devflow` CLI, MCP clients and the DevFlow Inspector can see the app's pending notifications and
channels, send and cancel test notifications, and follow every notification the app sends and every tap.

```csharp
#if DEBUG
builder.Services.AddShinyNotificationsDevFlow(); // after AddNotifications
builder.AddMauiDevFlowAgent();
#endif
```

| Tool | |
|---|---|
| `status` | Permission (checked, never requested), badge when supported, pending and channel counts, the app's notification delegates, and whether the app's own sends are recorded |
| `pending` | Scheduled notifications: id, title, message, channel, date, repeat or geofence trigger, badge, payload |
| `channels` | Channels with importance, sound and action buttons |
| `send_test` | Sends a notification now or after `delaySeconds`, with an optional channel and payload (changes app state) |
| `cancel` | Cancels one notification by `id`, or a `scope`: `all`, `pending` or `displayed` (changes app state) |
| `set_badge` | Sets the app icon badge; fails where the platform has no badge support (changes app state) |
| `clear` | Empties the plugin's event feed |

The `events` stream has one event per notification sent or cancelled, badge change, and tap or action.
`source` tells them apart: `app` for the app's own calls, `plugin` for the tools above, `user` for taps
(kind `entry`, with the action identifier and any reply text).

```bash
maui devflow extensions watch org.shiny.notifications events
```

MCP tools: `ext_notifications_status`, `ext_notifications_pending`, `ext_notifications_channels`,
`ext_notifications_send_test`, `ext_notifications_cancel`, `ext_notifications_set_badge`,
`ext_notifications_clear`, `ext_notifications_events`.

Payloads are included as JSON, cut to 2,048 characters. Turn that off with
`AddShinyNotificationsDevFlow(o => o.CapturePayloads = false)`.

## How it records

- **Taps and actions**: the plugin registers an extra `INotificationDelegate`. Shiny calls every
  registered delegate, so the app's own delegates still run.
- **The app's sends, cancels and badge changes**: `AddShinyNotificationsDevFlow` wraps the registered
  `INotificationManager`. Call it after `AddNotifications`; called before, there is nothing to wrap yet,
  and `status` reports `appCallsRecorded: false`. Taps and the plugin's own tools are recorded either way.
  When the platform's manager supports badges, the wrapper implements `ICanManageBadge` too, so
  `TrySetBadge` and `TryGetBadge` keep working. The unwrapped manager is `RecordingNotificationManager.Inner`.

## What the plugin can't see

- Notifications sent by code that resolves the platform `NotificationManager` class directly, or by
  Shiny internally (on Android: scheduled alarms firing, repeats being rescheduled, geofence triggers),
  bypass `INotificationManager` and are not recorded as sends. Their taps are still recorded.
- Shiny has no "notification shown" event (`OnSent` is not part of `INotificationDelegate`), so the feed
  shows when a scheduled notification was sent to the OS, not when it appeared.
- On Android, Shiny only processes a tap when at least one notification delegate is registered. The
  plugin's delegate counts, so in an app with no delegate of its own, Shiny now processes taps and clears
  the tapped notification from the tray, as it does in any app that has a delegate.
