namespace Shiny.BluetoothLE.MauiDevFlow;

/// <summary>Options for the Shiny.BluetoothLE DevFlow plugin.</summary>
public sealed class BleDevFlowOptions
{
    /// <summary>How many events the <c>events</c> stream keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 2000;

    /// <summary>How many GATT operations the <c>operations</c> tool keeps. Older ones are dropped.</summary>
    public int OperationCapacity { get; set; } = 500;

    /// <summary>
    /// Include characteristic and descriptor values, in hex, in events. Turn this off if the app's
    /// peripherals carry data you don't want leaving the app, even in a debug build. Lengths are still shown.
    /// </summary>
    public bool CaptureValues { get; set; } = true;

    /// <summary>Values longer than this many bytes are cut.</summary>
    public int MaxValueBytes { get; set; } = 64;

    /// <summary>
    /// Scanning reports every advertisement, often several a second per device. A device is reported when
    /// first seen, then again only after this long or when its signal moves by <see cref="ScanRssiDelta"/>.
    /// </summary>
    public TimeSpan ScanRepeatInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>A change in signal strength, in dBm, that reports a device again before <see cref="ScanRepeatInterval"/>.</summary>
    public int ScanRssiDelta { get; set; } = 10;

    /// <summary>
    /// Hand the app peripherals that record their reads, writes, notifications and connection requests.
    /// A peripheral is only wrapped when its optional interfaces (<see cref="INativePeripheral"/>,
    /// <see cref="ICanL2Cap"/>, <see cref="ICanRequestMtu"/>, <see cref="ICanPairPeripherals"/>) match a
    /// shape Shiny ships, so <c>is</c> checks keep working; any other peripheral is passed through untouched.
    /// Turn this off if the app casts peripherals to Shiny's platform classes; operation timing from the
    /// operation queue, scans and connection states are still recorded.
    /// </summary>
    public bool WrapPeripherals { get; set; } = true;
}
