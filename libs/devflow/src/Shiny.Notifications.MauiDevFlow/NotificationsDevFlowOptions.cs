namespace Shiny.Notifications.MauiDevFlow;

/// <summary>Options for the Shiny.Notifications DevFlow plugin.</summary>
public sealed class NotificationsDevFlowOptions
{
    /// <summary>How many events the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 500;

    /// <summary>
    /// Include each notification's payload, serialized to JSON, in its event. Turn this off if payloads
    /// carry data you don't want leaving the app, even in a debug build.
    /// </summary>
    public bool CapturePayloads { get; set; } = true;

    /// <summary>Payloads longer than this many characters of JSON are cut.</summary>
    public int MaxPayloadLength { get; set; } = 2048;
}
