namespace Shiny.Locations.MauiDevFlow;

/// <summary>Options for the Shiny.Locations DevFlow plugin.</summary>
public sealed class LocationsDevFlowOptions
{
    /// <summary>How many events the <c>events</c> stream keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>How many GPS and motion readings the <c>readings</c> tool keeps, each. Older ones are dropped.</summary>
    public int ReadingCapacity { get; set; } = 200;
}
