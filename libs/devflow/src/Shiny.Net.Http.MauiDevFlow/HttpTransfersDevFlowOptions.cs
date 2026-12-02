namespace Shiny.Net.Http.MauiDevFlow;

/// <summary>Options for the Shiny.Net.Http DevFlow plugin.</summary>
public sealed class HttpTransfersDevFlowOptions
{
    /// <summary>How many events the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>
    /// A progress event is published for a transfer when its progress crosses another step of this many
    /// percent (10 by default), when it reaches 100%, or when <see cref="ProgressInterval"/> has passed since
    /// its last progress event.
    /// </summary>
    public int ProgressStepPercent { get; set; } = 10;

    /// <summary>The longest a running transfer goes without a progress event, while Shiny reports progress.</summary>
    public TimeSpan ProgressInterval { get; set; } = TimeSpan.FromSeconds(1);
}
