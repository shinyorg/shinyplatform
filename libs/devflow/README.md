# Shiny DevFlow plugins

[DevFlow](https://github.com/dotnet/maui-labs) plugins for Shiny libraries. Each plugin lets the
`maui devflow` CLI, MCP clients (AI agents) and the DevFlow Inspector see what a library is doing inside a
running .NET MAUI app, and some let an agent simulate input a simulator can't produce.

> **Preview.** These build against `Microsoft.Maui.DevFlow.Extensibility` from
> [dotnet/maui-labs#782](https://github.com/dotnet/maui-labs/pull/782), which is not on nuget.org yet.

| Package | DevFlow namespace | What you get |
|---|---|---|
| `Shiny.Mediator.MauiDevFlow` | `org.shiny.mediator` | Every request, command, event and stream with handler, duration, outcome and cache state; registered handlers |

The full scope, including the plugins still to come, is in [docs/plan.md](docs/plan.md).

## Use a plugin

Add the package and one line in a debug build. The DevFlow agent finds the plugin in the app's services:

```csharp
#if DEBUG
builder.Services.AddShinyMediatorDevFlow();
builder.AddMauiDevFlowAgent();
#endif
```

```bash
maui devflow extensions list
maui devflow extensions watch org.shiny.mediator pipeline
maui devflow extensions call org.shiny.mediator messages '{"kind":"request"}'
```

MCP clients see each tool as `ext_{prefix}_{tool}`, e.g. `ext_mediator_messages`.

## Build

```bash
# Once, and again whenever the maui-labs branch changes: packs the DevFlow packages into artifacts/feed
eng/pack-maui-devflow.sh ../maui-labs

dotnet test devflow.slnx
```

## Layout

- `src/Shiny.{Library}.MauiDevFlow`: one plugin package per library family.
- `src/Shared`: helpers compiled into every plugin.
- `tests/`: each plugin runs inside a real DevFlow agent and is read back with `AgentClient`.
