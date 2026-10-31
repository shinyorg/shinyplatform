using System.Reactive;
using System.Reactive.Linq;

namespace Shiny.BluetoothLE.MauiDevFlow;

/// <summary>
/// A peripheral whose connection requests, characteristic and descriptor values, MTU requests, pairing and
/// L2CAP channels are recorded. Everything passes straight through to <see cref="Inner"/>.
/// </summary>
/// <remarks>
/// A wrapper hides optional interfaces from <c>is</c> checks, so a peripheral is only wrapped when its
/// optional interfaces are exactly one of the sets Shiny 6.5 ships, each with its own subclass:
/// <list type="bullet">
/// <item><see cref="INativePeripheral"/>, <see cref="ICanL2Cap"/>, <see cref="ICanRequestMtu"/> and <see cref="ICanPairPeripherals"/> (Android)</item>
/// <item><see cref="INativePeripheral"/> and <see cref="ICanL2Cap"/> (iOS, Mac Catalyst, macOS, Linux)</item>
/// <item><see cref="INativePeripheral"/> and <see cref="ICanPairPeripherals"/> (Windows)</item>
/// <item>none (Blazor WebAssembly)</item>
/// </list>
/// Any other peripheral is handed to the app unwrapped. Code that casts to Shiny's platform
/// <c>Peripheral</c> class breaks on a wrapper; turn <see cref="BleDevFlowOptions.WrapPeripherals"/> off for such apps.
/// </remarks>
public class MonitoredPeripheral : IPeripheral
{
    static readonly Type[] OptionalInterfaces =
    [
        typeof(INativePeripheral),
        typeof(ICanL2Cap),
        typeof(ICanRequestMtu),
        typeof(ICanPairPeripherals),
        typeof(ICanDoTransactions)
    ];

    private protected MonitoredPeripheral(IPeripheral inner, BleDevFlowRecorder recorder)
    {
        Inner = inner;
        Recorder = recorder;
        recorder.Seen(this);
        WatchStatus(inner, this, recorder);
    }

    /// <summary>The Shiny peripheral being monitored.</summary>
    public IPeripheral Inner { get; }

    internal BleDevFlowRecorder Recorder { get; }

    /// <summary>A wrapper with the same optional interfaces as <paramref name="inner"/>, or null when there is none.</summary>
    internal static MonitoredPeripheral? TryCreate(IPeripheral inner, BleDevFlowRecorder recorder, out string reason)
    {
        reason = "";
        try
        {
            var shape = OptionalInterfaces.Where(i => i.IsInstanceOfType(inner)).Select(i => i.Name).ToArray();
            MonitoredPeripheral? wrapper = string.Join(",", shape) switch
            {
                "" => new MonitoredPeripheral(inner, recorder),
                "INativePeripheral,ICanL2Cap" => new NativeL2CapPeripheral(inner, recorder),
                "INativePeripheral,ICanPairPeripherals" => new NativePairingPeripheral(inner, recorder),
                "INativePeripheral,ICanL2Cap,ICanRequestMtu,ICanPairPeripherals" => new NativeL2CapMtuPairingPeripheral(inner, recorder),
                _ => null
            };
            if (wrapper is null)
                reason = $"Its optional interfaces ({string.Join(", ", shape)}) are not a set the plugin wraps without hiding one.";
            return wrapper;
        }
        catch (Exception ex)
        {
            reason = $"Wrapping failed: {ex.GetType().Name}: {ex.Message}";
            return null;
        }
    }

    /// <summary>Passive subscriptions, kept for the app's lifetime like the peripheral itself.</summary>
    internal static void WatchStatus(IPeripheral inner, IPeripheral reported, BleDevFlowRecorder recorder)
    {
        try
        {
            inner.WhenStatusChanged().Subscribe(state => recorder.StatusChanged(reported, state), _ => { });
            inner.WhenConnectionFailed().Subscribe(ex => recorder.ConnectionFailed(reported, ex), _ => { });
        }
        catch
        {
            // Observing is optional.
        }
    }

    /// <inheritdoc />
    public string Uuid => Inner.Uuid;

    /// <inheritdoc />
    public string? Name => Inner.Name;

    /// <inheritdoc />
    public int Mtu => Inner.Mtu;

    /// <inheritdoc />
    public ConnectionState Status => Inner.Status;

    /// <inheritdoc />
    public void Connect(ConnectionConfig? config)
    {
        Recorder.ConnectRequested(this, config);
        Inner.Connect(config);
    }

    /// <inheritdoc />
    public void CancelConnection()
    {
        Recorder.DisconnectRequested(this);
        Inner.CancelConnection();
    }

    /// <inheritdoc />
    public IObservable<ConnectionState> WhenStatusChanged() => Inner.WhenStatusChanged();

    /// <inheritdoc />
    public IObservable<BleException> WhenConnectionFailed() => Inner.WhenConnectionFailed();

    /// <inheritdoc />
    public IObservable<Unit> WhenServicesChanged() => Inner.WhenServicesChanged();

    /// <inheritdoc />
    public IObservable<int> ReadRssi() => Inner.ReadRssi();

    /// <inheritdoc />
    public IObservable<BleServiceInfo> GetService(string serviceUuid) => Inner.GetService(serviceUuid);

    /// <inheritdoc />
    public IObservable<IReadOnlyList<BleServiceInfo>> GetServices() => Inner.GetServices();

    /// <inheritdoc />
    public IObservable<BleCharacteristicInfo> GetCharacteristic(string serviceUuid, string characteristicUuid)
        => Inner.GetCharacteristic(serviceUuid, characteristicUuid);

    /// <inheritdoc />
    public IObservable<IReadOnlyList<BleCharacteristicInfo>> GetCharacteristics(string serviceUuid)
        => Inner.GetCharacteristics(serviceUuid);

    /// <inheritdoc />
    public IObservable<BleCharacteristicResult> NotifyCharacteristic(string serviceUuid, string characteristicUuid, bool useIndicationsIfAvailable = true)
        => Characteristic("notify", serviceUuid, characteristicUuid, Inner.NotifyCharacteristic(serviceUuid, characteristicUuid, useIndicationsIfAvailable));

    /// <inheritdoc />
    public IObservable<BleCharacteristicInfo> WhenCharacteristicSubscriptionChanged(string serviceUuid, string characteristicUuid)
        => Inner.WhenCharacteristicSubscriptionChanged(serviceUuid, characteristicUuid);

    /// <inheritdoc />
    public IObservable<BleCharacteristicResult> ReadCharacteristic(string serviceUuid, string characteristicUuid)
        => Characteristic("read", serviceUuid, characteristicUuid, Inner.ReadCharacteristic(serviceUuid, characteristicUuid));

    /// <inheritdoc />
    public IObservable<BleCharacteristicResult> WriteCharacteristic(string serviceUuid, string characteristicUuid, byte[] data, bool withResponse = true)
        => Characteristic("write", serviceUuid, characteristicUuid, Inner.WriteCharacteristic(serviceUuid, characteristicUuid, data, withResponse));

    /// <inheritdoc />
    public IObservable<BleDescriptorInfo> GetDescriptor(string serviceUuid, string characteristicUuid, string descriptorUuid)
        => Inner.GetDescriptor(serviceUuid, characteristicUuid, descriptorUuid);

    /// <inheritdoc />
    public IObservable<IReadOnlyList<BleDescriptorInfo>> GetDescriptors(string serviceUuid, string characteristicUuid)
        => Inner.GetDescriptors(serviceUuid, characteristicUuid);

    /// <inheritdoc />
    public IObservable<BleDescriptorResult> ReadDescriptor(string serviceUuid, string characteristicUuid, string descriptorUuid)
        => Descriptor("descriptorRead", serviceUuid, characteristicUuid, Inner.ReadDescriptor(serviceUuid, characteristicUuid, descriptorUuid));

    /// <inheritdoc />
    public IObservable<BleDescriptorResult> WriteDescriptor(string serviceUuid, string characteristicUuid, string descriptorUuid, byte[] data)
        => Descriptor("descriptorWrite", serviceUuid, characteristicUuid, Inner.WriteDescriptor(serviceUuid, characteristicUuid, descriptorUuid, data));

    /// <inheritdoc />
    public override string ToString() => Inner.ToString() ?? Uuid;

    IObservable<BleCharacteristicResult> Characteristic(string operation, string service, string characteristic, IObservable<BleCharacteristicResult> source)
        => source.Do(
            result => Recorder.Characteristic(this, result),
            ex => Recorder.OperationFailed(this, operation, service, characteristic, ex));

    IObservable<BleDescriptorResult> Descriptor(string operation, string service, string characteristic, IObservable<BleDescriptorResult> source)
        => source.Do(
            result => Recorder.Descriptor(this, operation, result),
            ex => Recorder.OperationFailed(this, operation, service, characteristic, ex));

    private protected IObservable<int> RecordMtu(int requested, IObservable<int> source)
        => source.Do(
            mtu => Recorder.Feature(this, "mtu", $"requested {requested}, got {mtu}"),
            ex => Recorder.OperationFailed(this, $"mtu {requested}", null, null, ex));

    private protected IObservable<bool> RecordPairing(IObservable<bool> source)
        => source.Do(
            paired => Recorder.Feature(this, "pairing", paired ? "paired" : "not paired"),
            ex => Recorder.OperationFailed(this, "pairing", null, null, ex));

    private protected IObservable<L2CapChannel> RecordL2Cap(ushort psm, bool secure, IObservable<L2CapChannel> source)
        => source.Do(
            channel => Recorder.Feature(this, "l2cap", $"opened psm {psm}{(secure ? " (secure)" : "")}, channel {channel.Identifier}"),
            ex => Recorder.OperationFailed(this, $"l2cap psm {psm}", null, null, ex));
}

/// <summary>A <see cref="MonitoredPeripheral"/> for iOS, Mac Catalyst, macOS and Linux peripherals.</summary>
public sealed class NativeL2CapPeripheral : MonitoredPeripheral, INativePeripheral, ICanL2Cap
{
    internal NativeL2CapPeripheral(IPeripheral inner, BleDevFlowRecorder recorder) : base(inner, recorder) { }

    /// <inheritdoc />
    public object? NativeObject => ((INativePeripheral)Inner).NativeObject;

    /// <inheritdoc />
    public IObservable<L2CapChannel> OpenL2CapChannel(ushort psm, bool secure)
        => RecordL2Cap(psm, secure, ((ICanL2Cap)Inner).OpenL2CapChannel(psm, secure));
}

/// <summary>A <see cref="MonitoredPeripheral"/> for Windows peripherals.</summary>
public sealed class NativePairingPeripheral : MonitoredPeripheral, INativePeripheral, ICanPairPeripherals
{
    internal NativePairingPeripheral(IPeripheral inner, BleDevFlowRecorder recorder) : base(inner, recorder) { }

    /// <inheritdoc />
    public object? NativeObject => ((INativePeripheral)Inner).NativeObject;

    /// <inheritdoc />
    public PairingState PairingStatus => ((ICanPairPeripherals)Inner).PairingStatus;

    /// <inheritdoc />
    public IObservable<bool> PairingRequest(string? pin = null) => RecordPairing(((ICanPairPeripherals)Inner).PairingRequest(pin));
}

/// <summary>A <see cref="MonitoredPeripheral"/> for Android peripherals.</summary>
public sealed class NativeL2CapMtuPairingPeripheral : MonitoredPeripheral, INativePeripheral, ICanL2Cap, ICanRequestMtu, ICanPairPeripherals
{
    internal NativeL2CapMtuPairingPeripheral(IPeripheral inner, BleDevFlowRecorder recorder) : base(inner, recorder) { }

    /// <inheritdoc />
    public object? NativeObject => ((INativePeripheral)Inner).NativeObject;

    /// <inheritdoc />
    public IObservable<L2CapChannel> OpenL2CapChannel(ushort psm, bool secure)
        => RecordL2Cap(psm, secure, ((ICanL2Cap)Inner).OpenL2CapChannel(psm, secure));

    /// <inheritdoc />
    public IObservable<int> RequestMtu(int requestValue) => RecordMtu(requestValue, ((ICanRequestMtu)Inner).RequestMtu(requestValue));

    /// <inheritdoc />
    public PairingState PairingStatus => ((ICanPairPeripherals)Inner).PairingStatus;

    /// <inheritdoc />
    public IObservable<bool> PairingRequest(string? pin = null) => RecordPairing(((ICanPairPeripherals)Inner).PairingRequest(pin));
}
