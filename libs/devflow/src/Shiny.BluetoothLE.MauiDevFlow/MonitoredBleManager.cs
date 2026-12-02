using System.Reactive.Linq;

namespace Shiny.BluetoothLE.MauiDevFlow;

/// <summary>
/// Decorates the app's <see cref="IBleManager"/> so scans are recorded and peripherals come back as
/// <see cref="MonitoredPeripheral"/>s. The queue tracer can't see either: scans and connections never go
/// through Shiny's operation queue.
/// </summary>
/// <remarks>
/// A wrapper hides optional interfaces from <c>is</c> checks, so <see cref="Create"/> picks a subclass that
/// implements exactly the optional manager interfaces the app's manager does: <see cref="INativeBleManager"/>
/// (every platform) and <see cref="ICanViewPairedPeripherals"/> (Windows).
/// </remarks>
public class MonitoredBleManager : IBleManager
{
    readonly object gate = new();
    readonly Dictionary<string, IPeripheral> wrapped = new(StringComparer.OrdinalIgnoreCase);
    int scanning;

    private protected MonitoredBleManager(IBleManager inner, BleDevFlowRecorder recorder)
    {
        Inner = inner;
        Recorder = recorder;
    }

    /// <summary>The app's Shiny manager.</summary>
    public IBleManager Inner { get; }

    internal BleDevFlowRecorder Recorder { get; }

    internal static MonitoredBleManager Create(IBleManager inner, BleDevFlowRecorder recorder) => inner switch
    {
        MonitoredBleManager already => already,
        INativeBleManager native and ICanViewPairedPeripherals => new NativePairedMonitoredBleManager(native, recorder),
        INativeBleManager native => new NativeMonitoredBleManager(native, recorder),
        ICanViewPairedPeripherals paired => new PairedMonitoredBleManager(paired, recorder),
        _ => new MonitoredBleManager(inner, recorder)
    };

    /// <inheritdoc />
    public AccessState CurrentAccess => Inner.CurrentAccess;

    /// <inheritdoc />
    public bool IsScanning => Inner.IsScanning;

    /// <inheritdoc />
    public IObservable<AccessState> RequestAccess() => Inner.RequestAccess();

    /// <inheritdoc />
    public IPeripheral? GetKnownPeripheral(string peripheralUuid)
        => Inner.GetKnownPeripheral(peripheralUuid) is { } peripheral ? Wrap(peripheral) : null;

    /// <inheritdoc />
    public IEnumerable<IPeripheral> GetConnectedPeripherals()
        => Inner.GetConnectedPeripherals().Select(Wrap).ToArray();

    /// <inheritdoc />
    public IObservable<ScanResult> Scan(ScanConfig? scanConfig = null) => Observable.Create<ScanResult>(observer =>
    {
        Interlocked.Exchange(ref scanning, 1);
        Recorder.ScanStarted(scanConfig);
        var subscription = Inner
            .Scan(scanConfig)
            .Subscribe(
                result =>
                {
                    var app = result with { Peripheral = Wrap(result.Peripheral) };
                    Recorder.Scanned(app);
                    observer.OnNext(app);
                },
                ex =>
                {
                    Interlocked.Exchange(ref scanning, 0);
                    Recorder.ScanFailed(ex);
                    observer.OnError(ex);
                },
                () =>
                {
                    ScanEnded("completed");
                    observer.OnCompleted();
                });

        return () =>
        {
            subscription.Dispose();
            ScanEnded("disposed");
        };
    });

    /// <inheritdoc />
    public void StopScan()
    {
        Inner.StopScan();
        ScanEnded("stopScan");
    }

    void ScanEnded(string how)
    {
        if (Interlocked.Exchange(ref scanning, 0) == 1)
            Recorder.ScanStopped(how);
    }

    /// <summary>
    /// The peripheral the app gets: a <see cref="MonitoredPeripheral"/> when its shape is one Shiny ships
    /// and wrapping is on, otherwise the peripheral itself, still tracked for status.
    /// </summary>
    internal IPeripheral Wrap(IPeripheral peripheral)
    {
        if (peripheral is MonitoredPeripheral)
            return peripheral;

        lock (gate)
        {
            if (wrapped.TryGetValue(peripheral.Uuid, out var existing))
                return existing;

            var app = Recorder.Options.WrapPeripherals
                ? MonitoredPeripheral.TryCreate(peripheral, Recorder, out var reason) ?? Unwrapped(peripheral, reason)
                : Unwrapped(peripheral, "WrapPeripherals is off");
            wrapped[peripheral.Uuid] = app;
            return app;
        }
    }

    IPeripheral Unwrapped(IPeripheral peripheral, string reason)
    {
        Recorder.Seen(peripheral, reason);
        MonitoredPeripheral.WatchStatus(peripheral, peripheral, Recorder);
        return peripheral;
    }
}

/// <summary>A <see cref="MonitoredBleManager"/> for a manager that exposes its platform object.</summary>
public class NativeMonitoredBleManager : MonitoredBleManager, INativeBleManager
{
    readonly INativeBleManager native;

    internal NativeMonitoredBleManager(INativeBleManager inner, BleDevFlowRecorder recorder) : base(inner, recorder)
    {
        native = inner;
        try
        {
            inner.NativeObjectLoaded += (_, obj) => recorder.NativeObjectLoaded(obj);
        }
        catch
        {
            // Observing is optional.
        }
    }

    /// <inheritdoc />
    public object? NativeObject => native.NativeObject;

    /// <inheritdoc />
    public event EventHandler<object>? NativeObjectLoaded
    {
        add => native.NativeObjectLoaded += value;
        remove => native.NativeObjectLoaded -= value;
    }

    /// <inheritdoc />
    public Task SetNativeObjectAsync(object native, CancellationToken cancelToken = default)
        => this.native.SetNativeObjectAsync(native, cancelToken);
}

/// <summary>A <see cref="MonitoredBleManager"/> for a manager that lists paired peripherals.</summary>
public sealed class PairedMonitoredBleManager : MonitoredBleManager, ICanViewPairedPeripherals
{
    readonly ICanViewPairedPeripherals paired;

    internal PairedMonitoredBleManager(ICanViewPairedPeripherals inner, BleDevFlowRecorder recorder) : base(inner, recorder)
        => paired = inner;

    /// <inheritdoc />
    public IReadOnlyList<IPeripheral> GetPairedPeripherals() => paired.GetPairedPeripherals().Select(Wrap).ToList();
}

/// <summary>A <see cref="MonitoredBleManager"/> for a manager that does both (Windows).</summary>
public sealed class NativePairedMonitoredBleManager : NativeMonitoredBleManager, ICanViewPairedPeripherals
{
    readonly ICanViewPairedPeripherals paired;

    internal NativePairedMonitoredBleManager(INativeBleManager inner, BleDevFlowRecorder recorder) : base(inner, recorder)
        => paired = (ICanViewPairedPeripherals)inner;

    /// <inheritdoc />
    public IReadOnlyList<IPeripheral> GetPairedPeripherals() => paired.GetPairedPeripherals().Select(Wrap).ToList();
}
