# Shiny.Data.Sync.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for [Shiny.Data.Sync](https://shinylib.net/client/datasync/).
While a .NET MAUI app runs, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can see the sync
outbox, each endpoint's last pull, and every outbox and inbox moment as it happens, and can pull or
cancel on demand.

```csharp
#if DEBUG
builder.Services.AddShinyDataSyncDevFlow();
builder.AddMauiDevFlowAgent();
#endif
```

| Tool | |
|---|---|
| `status` | Manager registered and its type, outbox size by state, each endpoint (URL, direction, batching, retries, conflict policy, pull interval) with its last pull time and cursor, totals of sent, failed, conflicts, retries, pulls and received items, last error |
| `pending` | The outbox: operation id, endpoint, verb, entity id, state, attempts, last error, next attempt time, payload; filter by `endpoint` or `state` |
| `pull_all` | Pulls now through `PullAll`, or through `PullNow` for one `endpoint`, and returns each pull's items, cursor and error, and what was skipped (changes app state) |
| `cancel` | Cancels one outbox operation by `id`; its change is never sent (changes app state) |
| `cancel_all` | Cancels every outbox operation (changes app state) |
| `clear` | Empties the plugin's feed, totals and remembered pulls |

The `events` stream has one event per Shiny `SyncEvent`: `outboxQueued`, `outboxStarted`, `outboxSent`,
`outboxRetryScheduled` (with the next attempt time), `outboxFailed` and `outboxConflict` (with the HTTP
status), `outboxCanceled`, `inboxPullStarted`, `inboxItemReceived`, `inboxPullCompleted` (with item count and
cursor), `inboxPullFailed`, `tombstonesApplied`, and `outboxCleared` when `CancelAll` empties the outbox.
After a conflict, the next event carries a `resolution`: `acceptRemote` (Shiny reports it as
`outboxSent`) or `retryLocal`.

```bash
maui devflow extensions call org.shiny.sync pull_all '{"endpoint":"TodoItem"}'
maui devflow extensions watch org.shiny.sync events
```

MCP tools: `ext_sync_status`, `ext_sync_pending`, `ext_sync_pull_all`, `ext_sync_cancel`,
`ext_sync_cancel_all`, `ext_sync_clear`, `ext_sync_events`.

Payloads (outbox JSON and received items) are included, cut to 2,048 characters. Turn that off with
`AddShinyDataSyncDevFlow(o => o.CapturePayloads = false)`.

## How it works

The plugin follows `IDataSyncManager.Activity`, the engine's single stream of outbox and inbox events,
and the outbox store's `IRepository.ActionOccurred` for `CancelAll`. Endpoints come from Shiny's
`SyncEndpointRegistry`, and each endpoint's last pull time and cursor from Shiny's own `SyncCursor` rows,
so they are right even for pulls that happened before the agent started.

It registers **no extra `IDataSyncDelegate`**. Shiny calls every delegate for `OnSent`, `OnError` and
`OnReceived`, but takes the first delegate's answer to `OnConflict`, so an extra delegate registered
before the app's would decide the app's conflicts.

`pull_all` without an endpoint calls `PullAll`, which skips push-only endpoints, endpoints with a null
`MinPullInterval` (manual only) or one that hasn't elapsed, and pulls already running; the result lists
those. Pass `endpoint` (the entity type's short or full name) to force one with `PullNow`. Pulled items
go to the app's delegates and the cursors move, as for any pull.

## What the plugin can't see

| Gap | Upstream change that fixes it |
|---|---|
| Sync before the DevFlow agent starts the plugin (an Apple background launch, a pull at app start) is not in the feed or totals; `lastPulledAt` and the cursor still are. | An `ActivitySource` or a registrable `ISyncObserver` in Shiny.Data.Sync raised next to `Activity`, which the plugin could register at startup. |
| How a conflict was resolved is inferred from the engine's next event, and the server copy sent with the 409/412 is not visible. | Carry the `ConflictResolution` and the remote payload on the `OutboxConflict` `SyncEvent` (or a new `OutboxConflictResolved` event). |
| An extra delegate can't be used to observe, because `OnConflict` is first-answer-wins. | Let the delegate loop skip delegates that decline, e.g. an `OnConflict` returning `null`, or a separate observer interface. |
| `CancelAll<T>()` for one entity type removes operations with no event. | Raise `OutboxCanceled` per operation in `CancelAll<T>()` and `CancelAll()`. |
| Pulls through `SyncJob` and the connectivity trigger look the same as any other pull. | A trigger (`job`, `connectivity`, `manual`) on `InboxPullStarted`. |

Seen while testing on the managed HttpClient engine: an operation whose retry is scheduled after a
transient failure is not tried again until something else starts the outbox loop (another `Queue`, a
connectivity change, or an app restart), because the loop stops when no operation is ready yet. The
`pending` tool shows it with `nextAttemptAt` in the past.
