namespace Shiny.Obd.MauiDevFlow;

/// <summary>Options for the Shiny.Obd DevFlow plugin.</summary>
public sealed class ObdDevFlowOptions
{
    /// <summary>How many exchanges the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>
    /// Replace the app's OBD transport with an in-process ELM327 emulator: the app's
    /// <see cref="IObdConnection"/> talks to a virtual car with no Bluetooth, WiFi or adapter, so it runs on a
    /// simulator or emulator. The plugin's emulator tools then set what the car reports. Off by default.
    /// </summary>
    public bool UseEmulator { get; set; }

    /// <summary>
    /// Responses longer than this many characters are cut in events. Multi-frame replies (a VIN, a long DTC
    /// list) are a few hundred characters at most.
    /// </summary>
    public int MaxResponseLength { get; set; } = 1024;
}
