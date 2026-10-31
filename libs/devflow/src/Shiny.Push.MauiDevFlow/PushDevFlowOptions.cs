namespace Shiny.Push.MauiDevFlow;

/// <summary>Options for the Shiny.Push DevFlow plugin.</summary>
public sealed class PushDevFlowOptions
{
    /// <summary>How many events the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 500;

    /// <summary>
    /// Include each push's data, serialized to JSON, in its event. Turn this off if pushes carry data you
    /// don't want leaving the app, even in a debug build.
    /// </summary>
    public bool CaptureData { get; set; } = true;

    /// <summary>Data longer than this many characters of JSON is cut.</summary>
    public int MaxDataLength { get; set; } = 2048;
}
