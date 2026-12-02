# Shiny.Mediator.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for [Shiny.Mediator](https://github.com/shinyorg/shinyplatform).
While a .NET MAUI app runs, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can see every
request, command, event and stream the mediator handles.

```csharp
#if DEBUG
builder.Services.AddShinyMediatorDevFlow();
builder.AddMauiDevFlowAgent();
#endif
```

| Tool | |
|---|---|
| `status` | Messages handled and failed, handlers and middleware registered |
| `messages` | Totals per message type: count, failures, average and slowest duration, last error |
| `handlers` | Registered handlers and middleware, with the message, implementation and lifetime |
| `flush_stores` | Clears cache and offline stores, or one key (changes app state) |
| `clear` | Empties the plugin's feed and totals |

The `pipeline` stream has one event per message as it completes: kind, message type, handler, duration,
outcome, cache hit or miss, item count for streams, error, and the message as JSON. Events produce one
entry per handler.

```bash
maui devflow extensions watch org.shiny.mediator pipeline
```

MCP tools: `ext_mediator_status`, `ext_mediator_messages`, `ext_mediator_handlers`,
`ext_mediator_flush_stores`, `ext_mediator_clear`, `ext_mediator_pipeline_events`.

Messages are included as JSON, cut to 2,048 characters. Turn that off with
`AddShinyMediatorDevFlow(o => o.CaptureMessages = false)`.

The plugin adds its own middleware as the outermost of each kind, so durations include all other
middleware. Messages sent with middleware bypassed are not recorded.
