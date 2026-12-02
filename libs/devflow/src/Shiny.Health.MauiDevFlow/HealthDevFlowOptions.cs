namespace Shiny.Health.MauiDevFlow;

/// <summary>Options for the Shiny.Health DevFlow plugin.</summary>
public sealed class HealthDevFlowOptions
{
    /// <summary>How many events the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>
    /// Wrap the app's <see cref="IHealthService"/> so the reads, writes, permission requests and observations
    /// the app itself makes are recorded. On by default. With it off, only the plugin's own tool calls are
    /// recorded.
    /// </summary>
    public bool CaptureAppCalls { get; set; } = true;

    /// <summary>
    /// Include the samples written and observed in their events. On by default; turn it off if the data should
    /// not leave the app, even in a debug build. Reads are always summarized (count, total, average), never
    /// listed.
    /// </summary>
    public bool CaptureValues { get; set; } = true;

    /// <summary>How often the <c>observe_start</c> tool asks Health Connect for changes. Ignored on iOS.</summary>
    public TimeSpan ObservePollingInterval { get; set; } = TimeSpan.FromSeconds(5);
}
