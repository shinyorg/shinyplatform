using System.Collections.Concurrent;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Jobs.MauiDevFlow;

/// <summary>
/// Records the job runs the plugin starts. A singleton from app startup.
/// </summary>
/// <remarks>
/// Shiny.Jobs has no public run event: the job manager reports each run only through its protected
/// <c>LogJob</c> method. Runs the OS schedules (BGTaskScheduler, WorkManager, the foreground timer) are
/// therefore not recorded here. Jobs deriving from <see cref="Job"/> still show their last successful
/// run time, which <see cref="Job.Run"/> sets in memory on every run.
/// </remarks>
public sealed class JobsDevFlowRecorder
{
    readonly ConcurrentDictionary<Type, JobRunEvent> lastRuns = new();
    int runs;
    int failures;

    internal JobsDevFlowRecorder(JobsDevFlowOptions options)
    {
        Options = options;
        Runs = new DevFlowEventStream<JobRunEvent>(options.Capacity);
    }

    internal JobsDevFlowOptions Options { get; }

    /// <summary>Every run the plugin started, oldest first.</summary>
    public DevFlowEventStream<JobRunEvent> Runs { get; }

    internal int RunCount => Volatile.Read(ref runs);

    internal int FailureCount => Volatile.Read(ref failures);

    /// <summary>
    /// Records one finished run. <paramref name="exception"/> is the job's own failure, as reported in
    /// <see cref="JobRunResult.Exception"/>, or a failure of the job manager itself.
    /// </summary>
    internal JobRunEvent Record(Type? jobType, string trigger, DateTimeOffset startedAt, TimeSpan? elapsed, Exception? exception)
    {
        var outcome = exception switch
        {
            null => "ok",
            OperationCanceledException => "cancelled",
            _ => "error"
        };

        var evt = new JobRunEvent(
            jobType is null ? "(unknown)" : Describe.TypeName(jobType),
            jobType?.FullName,
            trigger,
            outcome,
            startedAt,
            elapsed is { } e ? Describe.Milliseconds(e) : null,
            Describe.Error(exception));

        Interlocked.Increment(ref runs);
        if (outcome == "error")
            Interlocked.Increment(ref failures);
        if (jobType is not null)
            lastRuns[jobType] = evt;

        Runs.Publish(evt);
        return evt;
    }

    internal JobRunEvent? GetLastRun(Type jobType) => lastRuns.TryGetValue(jobType, out var run) ? run : null;

    internal void Clear()
    {
        lastRuns.Clear();
        Interlocked.Exchange(ref runs, 0);
        Interlocked.Exchange(ref failures, 0);
        Runs.Clear();
    }
}

/// <summary>One job run started by the plugin.</summary>
/// <param name="Job">The job type, as a developer writes it.</param>
/// <param name="FullName">The job type's full name.</param>
/// <param name="Trigger"><c>run</c> or <c>run_all</c>: the tool that started it.</param>
/// <param name="Outcome"><c>ok</c>, <c>error</c> or <c>cancelled</c>.</param>
/// <param name="StartedAt">When the run started.</param>
/// <param name="DurationMs">How long the run took. Null for runs in a <c>run_all</c> batch, which Shiny times as a whole.</param>
/// <param name="Error">The exception, when the outcome is an error.</param>
public sealed record JobRunEvent(
    string Job,
    string? FullName,
    string Trigger,
    string Outcome,
    DateTimeOffset StartedAt,
    double? DurationMs,
    string? Error);
