namespace Shiny.Mediator.MauiDevFlow;

/// <summary>Options for the Shiny.Mediator DevFlow plugin.</summary>
public sealed class MediatorDevFlowOptions
{
    /// <summary>How many pipeline events the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>
    /// Include each message, serialized to JSON, in its pipeline event. Turn this off if messages carry
    /// data you don't want leaving the app, even in a debug build.
    /// </summary>
    public bool CaptureMessages { get; set; } = true;

    /// <summary>Messages longer than this many characters of JSON are cut.</summary>
    public int MaxMessageLength { get; set; } = 2048;
}
