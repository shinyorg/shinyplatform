# Shiny.Net.Http.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for [Shiny.Net.Http](https://shinylib.net/client/http/).
While a .NET MAUI app runs, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can list the
app's background uploads and downloads with their progress and speed, follow them as they change,
cancel, pause and resume them, and start a test download.

```csharp
#if DEBUG
builder.Services.AddShinyHttpTransfersDevFlow();
builder.AddMauiDevFlowAgent();
#endif
```

| Tool | |
|---|---|
| `status` | Manager registered and its type, transfers held by state, completed, failed and cancelled totals, last error, the app's transfer delegates, and what the plugin can't see |
| `transfers` | Transfers the manager holds: id, URI, method, upload or download, state, percent, bytes, speed, created, local file; filter by `status` or `contains` |
| `cancel` | Cancels one transfer by `id` and deletes a partial download (changes app state) |
| `pause` | Pauses one transfer by `id`; the result says whether Shiny changed its state (changes app state) |
| `resume` | Resumes one paused transfer by `id` (changes app state) |
| `cancel_all` | Cancels every transfer, the app's own included (changes app state) |
| `queue_test` | Queues a real download of `url` into the app's temp folder; the app's own delegates are called for it (changes app state) |
| `clear` | Empties the plugin's feed and totals |

The `events` stream has one event per change: `queued`; `progress`, on each 10% step, at 100%, or at most
every second, with the speed; `paused`, with why (`paused`, `pausedByNoNetwork`, `pausedByCostedNetwork`);
`resumed`; `canceled`; `completed`; `failed`, with the HTTP status code and error; and `cleared` when
`CancelAll` removes everything. Transfers queued by `queue_test` have ids starting `devflow-test-` and
`test: true`.

```bash
maui devflow extensions call org.shiny.transfers queue_test '{"url":"https://example.com/file.bin"}'
maui devflow extensions watch org.shiny.transfers events
```

MCP tools: `ext_transfers_status`, `ext_transfers_transfers`, `ext_transfers_cancel`, `ext_transfers_pause`,
`ext_transfers_resume`, `ext_transfers_cancel_all`, `ext_transfers_queue_test`, `ext_transfers_clear`,
`ext_transfers_events`.

Change the progress throttle with
`AddShinyHttpTransfersDevFlow(o => { o.ProgressStepPercent = 25; o.ProgressInterval = TimeSpan.FromSeconds(5); })`.

## How it works

- An extra `IHttpTransferDelegate` records completions and failures (with the HTTP status code) from app
  start, so transfers that finish before the agent starts, such as in an iOS background launch, are kept.
  Shiny calls every registered delegate, so the app's own still run; the plugin's never requeues, and it
  implements no `IAndroidForegroundServiceDelegate`, so it doesn't touch Android's notification.
- When the agent starts the plugin, it subscribes to `IHttpTransferManager.UpdateReceived` for progress,
  pause and cancel, and to the transfer store's `IRepository.ActionOccurred` for queued transfers,
  cancel-all, and state changes the manager raises no event for (the managed manager marks a dropped
  connection `PausedByNoNetwork` only in the store).
- Speed is the one Shiny reports (Apple, and every 2 seconds on the managed HttpClient manager), or
  one the plugin works out from successive progress updates.

## What the plugin can't see

| Gap | Upstream change that fixes it |
|---|---|
| `queued`, `progress`, `paused`, `resumed` and `canceled` events before the DevFlow agent starts the plugin. Completions and failures are kept from app start. | A transfer `ActivitySource` or an `IHttpTransferObserver` in Shiny.Net.Http raised from the managers' state changes, which the plugin could register at startup. |
| A dropped connection on the managed manager is visible only as a store change: no exception, no delegate call. The `paused` event says `pausedByNoNetwork` but not why. | Raise `UpdateReceived` (with the exception) from `HttpClientHttpTransferProcess.PauseTransfer`. |
| `CancelAll` on the managed manager raises no `UpdateReceived` per transfer, so the feed shows one `cleared` event rather than a `canceled` per transfer. | Raise `Canceled` for each transfer in `HttpClientHttpTransferManager.CancelAll`, as `Cancel` does. |
| Transfers that finished and were removed are not in `transfers`; Shiny keeps no history. Read the `events` stream for them. | None needed; a history would belong in the plugin, which keeps the feed. |

`queue_test` is a real transfer: the app's `OnCompleted` or `OnError` runs for it, and it appears in any
transfer list the app shows. The managed manager picks up a resumed transfer on its next pass, up to its
poll interval (10 seconds by default).
