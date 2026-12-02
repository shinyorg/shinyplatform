using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Jobs.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.Jobs. Registered by
/// <see cref="JobsDevFlowServiceCollectionExtensions.AddShinyJobsDevFlow"/>.
/// </summary>
public sealed class JobsDevFlowExtension(JobsDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.Jobs: registered background jobs and their run conditions, running one job or all of them on demand with duration and errors, and a feed of those runs.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.jobs";

    const string Category = "jobs";

    /// <summary>Said by the status tool, so an agent doesn't read an empty feed as "no job ran".</summary>
    internal const string ScheduledRunsNote =
        "Only runs started through this plugin's run and run_all tools are recorded. Runs the OS schedules are not visible, because Shiny.Jobs has no public run event. For jobs deriving from Shiny.Jobs.Job, lastRunTime in the jobs tool shows the last successful run in this process, whoever started it.";

    /// <summary>Tools are published to MCP as <c>ext_jobs_*</c>.</summary>
    public override string? ToolPrefix => "jobs";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Whether a job manager is registered, its access state, whether a run_all batch is in progress, how many jobs are registered, and how many runs the plugin has started and seen fail. Access comes from the manager's RequestAccess, which on iOS, Android and plain .NET only checks state.",
            "GET",
            "/status",
            async request => DevFlowResponse.Json(await GetStatusAsync().ConfigureAwait(false)),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "jobs",
            "Registered jobs with their run conditions (foreground, internet, charging, battery not low), the last successful run time for jobs deriving from Shiny.Jobs.Job, and the last run the plugin started.",
            "GET",
            "/jobs",
            Tool.Sync(request =>
            {
                var contains = request.GetString("contains");
                return GetJobs().Where(j => j.FullName.Matches(contains));
            }),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "contains": { "type": "string", "description": "Only jobs whose full type name contains this text." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "run",
            "Runs one registered job now, whatever its conditions, and returns its outcome, duration and error. The job does its real work.",
            "POST",
            "/run",
            RunAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "job": { "type": "string", "description": "The job type: its full name, or its short name when that is unique." }
                  },
                  "required": ["job"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "run_all",
            "Runs every registered job now through the job manager's RunAll, whatever their conditions, and returns each outcome. Fails if a batch is already running. The jobs do their real work.",
            "POST",
            "/run-all",
            RunAllAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "sequential": { "type": "boolean", "description": "Run the jobs one after another instead of concurrently." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's run feed and run history. Jobs are not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "runs",
            "Every job run started through this plugin as it finishes: job, trigger, outcome, duration and error. Runs the OS schedules are not included.",
            recorder.Runs,
            ["job", "trigger", "outcome", "durationMs", "error"]);
    }

    IJobManager? Manager => services.GetService<IJobManager>();

    internal async Task<JobsStatus> GetStatusAsync()
    {
        var manager = Manager;
        AccessState? access = null;
        string? accessError = null;
        if (manager is AbstractJobManager platform)
        {
            try
            {
                access = await platform.RequestAccess().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                accessError = Describe.Error(ex);
            }
        }

        return new JobsStatus(
            manager is not null,
            manager is null ? null : Describe.TypeName(manager.GetType()),
            access,
            accessError,
            (manager as AbstractJobManager)?.IsRunning,
            manager?.GetJobs().Count ?? 0,
            recorder.RunCount,
            recorder.FailureCount,
            ScheduledRunsVisible: false,
            ScheduledRunsNote);
    }

    internal IReadOnlyList<JobInfo> GetJobs()
    {
        var manager = Manager;
        if (manager is null)
            return [];

        return manager.GetJobs()
            .Select(kvp =>
            {
                var (type, reg) = kvp;
                // Jobs are singletons, so this is the instance the manager runs. Building it here is what
                // the manager would do on the job's first run.
                var job = TryResolve(type) as Job;
                return new JobInfo(
                    Describe.TypeName(type),
                    type.FullName ?? type.Name,
                    reg.RunOnForeground,
                    reg.RequiredInternetAccess,
                    reg.DeviceCharging,
                    reg.BatteryNotLow,
                    job?.LastRunTime,
                    job?.MinimumTime,
                    recorder.GetLastRun(type));
            })
            .OrderBy(j => j.FullName, StringComparer.Ordinal)
            .ToList();
    }

    async Task<DevFlowResponse> RunAsync(DevFlowRequest request)
    {
        if (Manager is not { } manager)
            return NotRegistered();

        var name = request.GetString("job");
        if (name is null)
            return DevFlowResponse.Error("Pass the job type in 'job'.");

        var registered = manager.GetJobs().Keys.ToList();
        var matches = Match(registered, name);
        if (matches.Count == 0)
            return DevFlowResponse.Error(
                $"No registered job matches '{name}'. Registered: {string.Join(", ", registered.Select(t => t.FullName))}",
                404);
        if (matches.Count > 1)
            return DevFlowResponse.Error(
                $"'{name}' matches several jobs; pass the full name: {string.Join(", ", matches.Select(t => t.FullName))}",
                409);

        var jobType = matches[0];
        var startedAt = DateTimeOffset.UtcNow;
        var started = Stopwatch.GetTimestamp();
        Exception? error;
        try
        {
            var result = await manager.RunJob(jobType, request.CancellationToken).ConfigureAwait(false);
            error = result.Exception;
        }
        catch (Exception ex)
        {
            // AbstractJobManager reports a failing job in its result; this is anything else.
            error = ex;
        }

        return DevFlowResponse.Json(recorder.Record(jobType, "run", startedAt, Stopwatch.GetElapsedTime(started), error));
    }

    async Task<DevFlowResponse> RunAllAsync(DevFlowRequest request)
    {
        if (Manager is not { } manager)
            return NotRegistered();

        // RunAll quietly returns nothing while a batch runs; say so instead of reporting zero jobs.
        if (manager is AbstractJobManager { IsRunning: true })
            return DevFlowResponse.Error("A batch of jobs is already running.", 409);

        var sequential = request.GetBool("sequential");
        var startedAt = DateTimeOffset.UtcNow;
        var started = Stopwatch.GetTimestamp();
        var results = (await manager.RunAll(request.CancellationToken, sequential).ConfigureAwait(false)).ToList();
        var elapsed = Stopwatch.GetElapsedTime(started);

        var runs = results
            .Select(r => recorder.Record(r.Job?.JobType, "run_all", startedAt, null, r.Exception))
            .ToList();

        return DevFlowResponse.Json(new RunAllResult(
            runs.Count,
            runs.Count(r => r.Outcome == "error"),
            sequential,
            Describe.Milliseconds(elapsed),
            runs));
    }

    object? TryResolve(Type type)
    {
        try
        {
            return services.GetService(type);
        }
        catch
        {
            // A job that can't be built here fails the same way when it runs; the listing shouldn't.
            return null;
        }
    }

    /// <summary>Full name first, ignoring case; otherwise the short name.</summary>
    internal static IReadOnlyList<Type> Match(IReadOnlyCollection<Type> types, string name)
    {
        var byFullName = types.Where(t => string.Equals(t.FullName, name, StringComparison.OrdinalIgnoreCase)).ToList();
        if (byFullName.Count > 0)
            return byFullName;

        return types
            .Where(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(Describe.TypeName(t), name, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    static DevFlowResponse NotRegistered()
        => DevFlowResponse.Error("Shiny.Jobs is not registered in the app. Call services.AddJob<T>().", 409);
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="ManagerRegistered">True when the app registered an <see cref="IJobManager"/>.</param>
/// <param name="Manager">The job manager's type.</param>
/// <param name="Access">The manager's access state.</param>
/// <param name="AccessError">Why the access state could not be read.</param>
/// <param name="IsRunning">True while a <c>RunAll</c> batch is in progress.</param>
/// <param name="Jobs">How many jobs are registered.</param>
/// <param name="RunsRecorded">Runs the plugin started, since it started or was cleared.</param>
/// <param name="Failures">How many of those failed.</param>
/// <param name="ScheduledRunsVisible">Always false: runs the OS schedules are not observable.</param>
/// <param name="Note">What the plugin can and can't see.</param>
public sealed record JobsStatus(
    bool ManagerRegistered,
    string? Manager,
    AccessState? Access,
    string? AccessError,
    bool? IsRunning,
    int Jobs,
    int RunsRecorded,
    int Failures,
    bool ScheduledRunsVisible,
    string Note);

/// <summary>A registered job, from the <c>jobs</c> tool.</summary>
/// <param name="Job">The job type, as a developer writes it.</param>
/// <param name="FullName">The job type's full name, which the <c>run</c> tool accepts.</param>
/// <param name="RunOnForeground">The job may run while the app is in the foreground.</param>
/// <param name="RequiredInternetAccess">The internet access the job needs.</param>
/// <param name="DeviceCharging">The job runs only while charging.</param>
/// <param name="BatteryNotLow">The job runs only when the battery is not low.</param>
/// <param name="LastRunTime">For jobs deriving from <see cref="Job"/>: the last successful run in this process, however it was started.</param>
/// <param name="MinimumTime">For jobs deriving from <see cref="Job"/>: the minimum time between runs.</param>
/// <param name="LastPluginRun">The last run the plugin started.</param>
public sealed record JobInfo(
    string Job,
    string FullName,
    bool RunOnForeground,
    InternetAccess RequiredInternetAccess,
    bool DeviceCharging,
    bool BatteryNotLow,
    DateTimeOffset? LastRunTime,
    TimeSpan? MinimumTime,
    JobRunEvent? LastPluginRun);

/// <summary>Result of the <c>run_all</c> tool.</summary>
public sealed record RunAllResult(int Count, int Failed, bool Sequential, double DurationMs, IReadOnlyList<JobRunEvent> Runs);
