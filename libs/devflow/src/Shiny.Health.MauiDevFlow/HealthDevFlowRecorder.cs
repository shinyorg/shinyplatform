using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Health.MauiDevFlow;

/// <summary>
/// Records what the app reads from and writes to the platform health store. A singleton from app startup, so
/// calls made before the DevFlow agent starts are kept.
/// </summary>
public sealed class HealthDevFlowRecorder
{
    static readonly AsyncLocal<bool> runningTool = new();

    int reads;
    int writes;
    int errors;

    internal HealthDevFlowRecorder(HealthDevFlowOptions options)
    {
        Options = options;
        Events = new DevFlowEventStream<HealthEvent>(options.Capacity);
    }

    internal HealthDevFlowOptions Options { get; }

    /// <summary>Reads, writes, permission requests and observed samples, oldest first.</summary>
    public DevFlowEventStream<HealthEvent> Events { get; }

    /// <summary>Why the app's health service could not be wrapped, if it could not.</summary>
    internal string? WrapError { get; set; }

    internal int ReadCount => Volatile.Read(ref reads);

    internal int WriteCount => Volatile.Read(ref writes);

    internal int ErrorCount => Volatile.Read(ref errors);

    internal static bool InTool => runningTool.Value;

    /// <summary>Marks health calls made by the plugin's own tools. Dispose to end.</summary>
    internal static IDisposable ToolScope()
    {
        runningTool.Value = true;
        return new ToolScopeEnd();
    }

    internal void Read(DataType type, DateTimeOffset start, DateTimeOffset end, Interval? interval, TimeSpan elapsed, System.Collections.ICollection? results, Exception? exception)
    {
        try
        {
            Interlocked.Increment(ref reads);
            Count(exception);

            double? total = null;
            double? average = null;
            if (results is { Count: > 0 } && results.OfType<NumericHealthResult>().ToList() is { Count: > 0 } numeric)
            {
                total = Math.Round(numeric.Sum(r => r.Value), 2);
                average = Math.Round(numeric.Average(r => r.Value), 2);
            }

            Events.Publish(new HealthEvent(
                "read",
                type,
                Source,
                start,
                end,
                interval,
                results?.Count,
                total,
                average,
                null,
                Describe.Milliseconds(elapsed),
                Outcome(exception),
                Describe.Error(exception)));
        }
        catch
        {
            // A recorder failure must never fail the app's call.
        }
    }

    internal void Written(HealthResult result, TimeSpan elapsed, Exception? exception)
    {
        try
        {
            Interlocked.Increment(ref writes);
            Count(exception);
            Events.Publish(new HealthEvent(
                "write",
                result.Type,
                Source,
                result.Start,
                result.End,
                null,
                null,
                null,
                null,
                Options.CaptureValues ? Describe.Json(result) : null,
                Describe.Milliseconds(elapsed),
                Outcome(exception),
                Describe.Error(exception)));
        }
        catch
        {
            // As above.
        }
    }

    internal void Observed(HealthResult result, string source)
    {
        try
        {
            Events.Publish(new HealthEvent(
                "observed",
                result.Type,
                source,
                result.Start,
                result.End,
                null,
                null,
                result is NumericHealthResult numeric ? numeric.Value : null,
                null,
                Options.CaptureValues ? Describe.Json(result) : null,
                null,
                "ok",
                null));
        }
        catch
        {
            // As above.
        }
    }

    /// <summary>An observation starting, ending or failing, or a permission request.</summary>
    internal void Note(string kind, DataType? type, string source, string? detail, TimeSpan? elapsed = null, Exception? exception = null)
    {
        try
        {
            Count(exception);
            Events.Publish(new HealthEvent(
                kind,
                type,
                source,
                null,
                null,
                null,
                null,
                null,
                null,
                detail,
                elapsed is { } e ? Describe.Milliseconds(e) : null,
                Outcome(exception),
                Describe.Error(exception)));
        }
        catch
        {
            // As above.
        }
    }

    internal void Clear()
    {
        Interlocked.Exchange(ref reads, 0);
        Interlocked.Exchange(ref writes, 0);
        Interlocked.Exchange(ref errors, 0);
        Events.Clear();
    }

    internal static string Source => runningTool.Value ? "devflow" : "app";

    void Count(Exception? exception)
    {
        if (exception is not null and not OperationCanceledException)
            Interlocked.Increment(ref errors);
    }

    static string Outcome(Exception? exception) => exception switch
    {
        null => "ok",
        OperationCanceledException => "cancelled",
        _ => "error"
    };

    sealed class ToolScopeEnd : IDisposable
    {
        public void Dispose() => runningTool.Value = false;
    }
}

/// <summary>One health store call or observed sample.</summary>
/// <param name="Kind"><c>read</c>, <c>write</c>, <c>observed</c>, <c>permissions</c>, <c>observe_started</c>, <c>observe_stopped</c> or <c>observe_failed</c>.</param>
/// <param name="DataType">The data type, e.g. <c>stepCount</c>.</param>
/// <param name="Source"><c>app</c>, or <c>devflow</c> for the plugin's own tool calls.</param>
/// <param name="Start">The start of the range read, or of the sample.</param>
/// <param name="End">The end of the range read, or of the sample.</param>
/// <param name="Interval">The bucketing interval of a read.</param>
/// <param name="Count">How many results a read returned.</param>
/// <param name="Total">The sum of a numeric read's values, or an observed sample's value.</param>
/// <param name="Average">The average of a numeric read's values.</param>
/// <param name="Detail">The sample as JSON for writes and observations, or the permissions asked for and granted.</param>
/// <param name="DurationMs">How long the call took.</param>
/// <param name="Outcome"><c>ok</c>, <c>error</c> or <c>cancelled</c>.</param>
/// <param name="Error">The exception, when the call failed.</param>
public sealed record HealthEvent(
    string Kind,
    DataType? DataType,
    string Source,
    DateTimeOffset? Start,
    DateTimeOffset? End,
    Interval? Interval,
    int? Count,
    double? Total,
    double? Average,
    string? Detail,
    double? DurationMs,
    string Outcome,
    string? Error);
