using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using Shiny.BluetoothLE;
using Shiny.BluetoothLE.Intrastructure;

namespace Shiny.MauiDevFlow.Tests;

// The plain net10.0 Shiny.BluetoothLE only has the browser manager, so the manager and peripherals are
// fakes. Like Shiny's platform peripherals, the fakes run their GATT operations through the app's
// IOperationQueue with QueueToObservable, so the queue sees the same caller names it does on a device.

public class FakeBleManager : INativeBleManager, IDisposable
{
    readonly Subject<ScanResult> scan = new();

    public List<FakePeripheral> Known { get; } = [];
    public AccessState CurrentAccess => AccessState.Available;
    public bool IsScanning { get; private set; }
    public object? NativeObject { get; private set; }
    public bool Disposed { get; private set; }

    public event EventHandler<object>? NativeObjectLoaded;

    public IObservable<AccessState> RequestAccess() => Observable.Return(AccessState.Available);
    public IPeripheral? GetKnownPeripheral(string peripheralUuid) => Known.FirstOrDefault(p => p.Uuid == peripheralUuid);
    public IEnumerable<IPeripheral> GetConnectedPeripherals() => Known.Where(p => p.Status == ConnectionState.Connected);
    public void StopScan() => IsScanning = false;

    public Task SetNativeObjectAsync(object native, CancellationToken cancelToken = default)
    {
        LoadNative(native);
        return Task.CompletedTask;
    }

    /// <summary>What the platform manager does the first time Bluetooth is used.</summary>
    public void LoadNative(object native)
    {
        NativeObject = native;
        NativeObjectLoaded?.Invoke(this, native);
    }

    public IObservable<ScanResult> Scan(ScanConfig? scanConfig = null) => Observable.Create<ScanResult>(observer =>
    {
        IsScanning = true;
        var sub = scan.Subscribe(observer);
        return () =>
        {
            IsScanning = false;
            sub.Dispose();
        };
    });

    public void Advertise(FakePeripheral peripheral, int rssi)
        => scan.OnNext(new ScanResult(peripheral, rssi, new FakeAdvertisement(peripheral.Name)));

    public void Dispose() => Disposed = true;
}

/// <summary>A manager with no optional interfaces, as in Blazor WebAssembly.</summary>
public class PlainBleManager(FakeBleManager inner) : IBleManager
{
    public AccessState CurrentAccess => inner.CurrentAccess;
    public bool IsScanning => inner.IsScanning;
    public IObservable<AccessState> RequestAccess() => inner.RequestAccess();
    public IPeripheral? GetKnownPeripheral(string peripheralUuid) => inner.GetKnownPeripheral(peripheralUuid);
    public IEnumerable<IPeripheral> GetConnectedPeripherals() => inner.GetConnectedPeripherals();
    public void StopScan() => inner.StopScan();
    public IObservable<ScanResult> Scan(ScanConfig? scanConfig = null) => inner.Scan(scanConfig);
}

public sealed class FakeAdvertisement(string? localName) : IAdvertisementData
{
    public string? LocalName => localName;
    public bool? IsConnectable => true;
    public AdvertisementServiceData[]? ServiceData => null;
    public ManufacturerData? ManufacturerData => null;
    public string[]? ServiceUuids => ["180d"];
    public int? TxPower => null;
}

/// <summary>A peripheral with no optional interfaces, as in Blazor WebAssembly.</summary>
public class FakePeripheral(string uuid, string name, IOperationQueue queue) : IPeripheral
{
    readonly BehaviorSubject<ConnectionState> status = new(ConnectionState.Disconnected);
    readonly Subject<BleCharacteristicResult> notifications = new();

    public string Uuid => uuid;
    public string? Name => name;
    public int Mtu { get; protected set; } = 23;
    public ConnectionState Status => status.Value;
    public List<string> Calls { get; } = [];

    /// <summary>When set, a characteristic read holds the queue until this completes.</summary>
    public TaskCompletionSource? ReadGate { get; set; }

    public void SetStatus(ConnectionState state) => status.OnNext(state);

    public void Notify(string characteristic, byte[] data)
        => notifications.OnNext(new BleCharacteristicResult(Info(characteristic), BleCharacteristicEvent.Notification, data));

    public void Connect(ConnectionConfig? config) => Calls.Add("connect");
    public void CancelConnection()
    {
        Calls.Add("cancel");
        SetStatus(ConnectionState.Disconnected);
    }

    public IObservable<ConnectionState> WhenStatusChanged() => status;
    public IObservable<BleException> WhenConnectionFailed() => Observable.Never<BleException>();
    public IObservable<Unit> WhenServicesChanged() => Observable.Never<Unit>();

    public IObservable<int> ReadRssi() => queue.QueueToObservable(_ => Task.FromResult(-50));

    public IObservable<BleServiceInfo> GetService(string serviceUuid) => Observable.Return(new BleServiceInfo(serviceUuid));
    public IObservable<IReadOnlyList<BleServiceInfo>> GetServices() => Observable.Return<IReadOnlyList<BleServiceInfo>>([new BleServiceInfo("180d")]);
    public IObservable<BleCharacteristicInfo> GetCharacteristic(string serviceUuid, string characteristicUuid) => Observable.Return(Info(characteristicUuid));
    public IObservable<IReadOnlyList<BleCharacteristicInfo>> GetCharacteristics(string serviceUuid) => Observable.Return<IReadOnlyList<BleCharacteristicInfo>>([]);

    public IObservable<BleCharacteristicResult> NotifyCharacteristic(string serviceUuid, string characteristicUuid, bool useIndicationsIfAvailable = true)
        => notifications.Where(r => r.Characteristic.Uuid == characteristicUuid);

    public IObservable<BleCharacteristicInfo> WhenCharacteristicSubscriptionChanged(string serviceUuid, string characteristicUuid) => Observable.Never<BleCharacteristicInfo>();

    public IObservable<BleCharacteristicResult> ReadCharacteristic(string serviceUuid, string characteristicUuid) => queue.QueueToObservable(async _ =>
    {
        if (ReadGate is { } gate)
            await gate.Task;
        if (characteristicUuid == "dead")
            throw new InvalidOperationException("no such characteristic");
        return new BleCharacteristicResult(Info(characteristicUuid), BleCharacteristicEvent.Read, [0x01]);
    });

    public IObservable<BleCharacteristicResult> WriteCharacteristic(string serviceUuid, string characteristicUuid, byte[] data, bool withResponse = true)
        => queue.QueueToObservable(_ => Task.FromResult(new BleCharacteristicResult(
            Info(characteristicUuid),
            withResponse ? BleCharacteristicEvent.Write : BleCharacteristicEvent.WriteWithoutResponse,
            data)));

    public IObservable<BleDescriptorInfo> GetDescriptor(string serviceUuid, string characteristicUuid, string descriptorUuid)
        => Observable.Return(new BleDescriptorInfo(Info(characteristicUuid), descriptorUuid));

    public IObservable<IReadOnlyList<BleDescriptorInfo>> GetDescriptors(string serviceUuid, string characteristicUuid)
        => Observable.Return<IReadOnlyList<BleDescriptorInfo>>([]);

    public IObservable<BleDescriptorResult> ReadDescriptor(string serviceUuid, string characteristicUuid, string descriptorUuid)
        => queue.QueueToObservable(_ => Task.FromResult(new BleDescriptorResult(new BleDescriptorInfo(Info(characteristicUuid), descriptorUuid), [0x01, 0x00])));

    public IObservable<BleDescriptorResult> WriteDescriptor(string serviceUuid, string characteristicUuid, string descriptorUuid, byte[] data)
        => queue.QueueToObservable(_ => Task.FromResult(new BleDescriptorResult(new BleDescriptorInfo(Info(characteristicUuid), descriptorUuid), data)));

    static BleCharacteristicInfo Info(string uuid)
        => new(new BleServiceInfo("180d"), uuid, false, CharacteristicProperties.Read | CharacteristicProperties.Notify | CharacteristicProperties.Write);
}

/// <summary>The shape of Shiny's Android peripheral.</summary>
public class AndroidPeripheral(string uuid, string name, IOperationQueue queue)
    : FakePeripheral(uuid, name, queue), INativePeripheral, ICanL2Cap, ICanRequestMtu, ICanPairPeripherals
{
    public object? NativeObject { get; } = new object();
    public PairingState PairingStatus { get; private set; } = PairingState.NotPaired;

    public IObservable<L2CapChannel> OpenL2CapChannel(ushort psm, bool secure)
        => Observable.Return(new L2CapChannel(psm, "chan-1", _ => Observable.Return(Unit.Default), Observable.Never<byte[]>()));

    public IObservable<int> RequestMtu(int requestValue) => Observable.Return(Mtu = Math.Min(requestValue, 247));

    public IObservable<bool> PairingRequest(string? pin = null)
    {
        PairingStatus = PairingState.Paired;
        return Observable.Return(true);
    }
}

/// <summary>The shape of Shiny's Apple and Linux peripherals.</summary>
public class ApplePeripheral(string uuid, string name, IOperationQueue queue)
    : FakePeripheral(uuid, name, queue), INativePeripheral, ICanL2Cap
{
    public object? NativeObject { get; } = new object();

    public IObservable<L2CapChannel> OpenL2CapChannel(ushort psm, bool secure)
        => Observable.Return(new L2CapChannel(psm, "chan-1", _ => Observable.Return(Unit.Default), Observable.Never<byte[]>()));
}

/// <summary>A shape Shiny does not ship, so the plugin can't wrap it without hiding an interface.</summary>
public class OddPeripheral(string uuid, string name, IOperationQueue queue)
    : FakePeripheral(uuid, name, queue), ICanRequestMtu
{
    public IObservable<int> RequestMtu(int requestValue) => Observable.Return(requestValue);
}

public class AppBleDelegate : BleDelegate
{
    public List<AccessState> AdapterStates { get; } = [];

    public override Task OnAdapterStateChanged(AccessState state)
    {
        lock (AdapterStates)
            AdapterStates.Add(state);
        return Task.CompletedTask;
    }
}
