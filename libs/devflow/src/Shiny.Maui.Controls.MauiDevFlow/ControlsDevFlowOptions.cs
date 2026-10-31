namespace Shiny.Maui.Controls.MauiDevFlow;

/// <summary>Options for the Shiny.Maui.Controls DevFlow plugin.</summary>
public sealed class ControlsDevFlowOptions
{
    /// <summary>How many events the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>
    /// Start with scanner simulation on: barcode scans never open the camera and wait for the
    /// <c>inject_barcode</c> tool. Useful for simulator builds driven by an AI agent.
    /// </summary>
    public bool SimulateScanner { get; set; }

    /// <summary>
    /// Record images served from the memory cache in the event feed. Off by default: a scrolling list hits
    /// the memory cache for every cell. They are counted in <c>image_cache</c> either way.
    /// </summary>
    public bool RecordMemoryCacheHits { get; set; }

    /// <summary>Barcode values, toast text and image URIs longer than this are cut.</summary>
    public int MaxTextLength { get; set; } = 1024;
}
