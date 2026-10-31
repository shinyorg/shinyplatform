# Shiny.Jobs.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for [Shiny.Jobs](https://shinylib.net/client/jobs/).
While a .NET MAUI app runs, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can list the
app's background jobs and run them on demand, without waiting for the OS to schedule them.

```csharp
#if DEBUG
builder.Services.AddShinyJobsDevFlow();
builder.AddMauiDevFlowAgent();
#endif
```

| Tool | |
|---|---|
| `status` | Whether a job manager is registered, its access state, whether a `RunAll` batch is in progress, job count, runs and failures recorded |
| `jobs` | Registered jobs with their conditions (foreground, internet, charging, battery not low), last successful run time, and the last run the plugin started |
| `run` | Runs one job now by full or short type name, and returns its outcome, duration and error (changes app state) |
| `run_all` | Runs every job through `IJobManager.RunAll`, concurrently or with `sequential=true` (changes app state) |
| `clear` | Empties the plugin's run feed and history |

The `runs` stream has one event per run the plugin started: job, trigger (`run` or `run_all`), outcome,
duration and error. Shiny times a `run_all` batch as a whole, so those runs have no duration of their own.

```bash
maui devflow extensions watch org.shiny.jobs runs
```

MCP tools: `ext_jobs_status`, `ext_jobs_jobs`, `ext_jobs_run`, `ext_jobs_run_all`, `ext_jobs_clear`,
`ext_jobs_runs_events`.

## What the plugin can't see

**Runs the OS schedules are not recorded.** Shiny.Jobs has no public run event: the job manager reports
each start, finish and failure only through its protected `LogJob` method. So the `runs` feed and the
`lastPluginRun` field cover only the runs started through `run` and `run_all`, and the `status` tool says
so. For jobs that derive from `Shiny.Jobs.Job`, the `jobs` tool also shows `lastRunTime`, which Shiny sets
in memory after every successful run in this process, whoever started it.

`run` and `run_all` ignore a job's conditions, as `IJobManager.RunJob` and `RunAll` do, and the jobs do
their real work.
