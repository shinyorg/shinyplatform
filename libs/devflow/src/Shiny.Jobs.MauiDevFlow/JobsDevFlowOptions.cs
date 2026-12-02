namespace Shiny.Jobs.MauiDevFlow;

/// <summary>Options for the Shiny.Jobs DevFlow plugin.</summary>
public sealed class JobsDevFlowOptions
{
    /// <summary>How many run events the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 500;
}
