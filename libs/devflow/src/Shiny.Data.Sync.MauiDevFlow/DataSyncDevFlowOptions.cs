namespace Shiny.Data.Sync.MauiDevFlow;

/// <summary>Options for the Shiny.Data.Sync DevFlow plugin.</summary>
public sealed class DataSyncDevFlowOptions
{
    /// <summary>How many events the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>
    /// Include operation payloads and received items, as JSON, in the <c>pending</c> tool and the events.
    /// Turn this off if synced entities carry data you don't want leaving the app, even in a debug build.
    /// </summary>
    public bool CapturePayloads { get; set; } = true;

    /// <summary>Payloads longer than this many characters are cut.</summary>
    public int MaxPayloadLength { get; set; } = 2048;
}
