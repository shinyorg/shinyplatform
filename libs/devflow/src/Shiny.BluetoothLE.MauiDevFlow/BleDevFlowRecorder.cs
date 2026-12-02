using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.BluetoothLE.MauiDevFlow;

/// <summary>
/// Records what the app does with Bluetooth: scans, connections, GATT traffic and the operation queue.
/// A singleton from app startup, so activity before the DevFlow agent starts (including a background
/// launch that reconnects a peripheral) is kept.
/// </summary>
/// <remarks>Every method that a capture hook calls catches its own exceptions, so recording never breaks the app's call.</remarks>
public sealed class BleDevFlowRecorder
{
    readonly object gate = new();
    readonly Dictionary<string, KnownPeripheral> peripherals = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, OperationTotals> totals = new(StringComparer.Ordinal);
    readonly Queue<BleOperation> operations = new();
    int inFlight;
    int waiting;

    internal BleDevFlowRecorder(BleDevFlowOptions options)
    {
        Options = options;
        Events = new DevFlowEventStream<BleEvent>(options.Capacity);
    }

    internal BleDevFlowOptions Options { get; }

    /// <summary>Scans, connections, GATT traffic and adapter changes, oldest first.</summary>
    public DevFlowEventStream<BleEvent> Events { get; }

    /// <summary>True when the app's <see cref="IBleManager"/> was decorated, so scans and peripherals are seen.</summary>
    internal bool ManagerMonitored { get; set; }

    /// <summary>True when the app's <c>IOperationQueue</c> is traced.</summary>
    internal bool QueueTraced { get; set; }

    /// <summary>True when the plugin added its own <see cref="IBleDelegate"/>.</summary>
    internal bool DelegateObserved { get; set; }

    internal int KnownPeripheralCount
    {
        get { lock (gate) return peripherals.Count; }
    }

    internal int UnwrappedPeripheralCount
    {
        get { lock (gate) return peripherals.Values.Count(p => p.Unwrapped is not null); }
    }

    // ---- Scans

    internal void ScanStarted(ScanConfig? config) => Safe(() =>
        Publish("scanStart", null, null, detail: config?.ServiceUuids is { Length: > 0 } uuids
            ? $"services {string.Join(",", uuids)}"
            : "all devices"));

    internal void ScanStopped(string how) => Safe(() => Publish("scanStop", null, null, detail: how));

    internal void ScanFailed(Exception ex) => Safe(() => Publish("scanError", null, null, detail: Describe.Error(ex)));

    internal void Scanned(ScanResult result) => Safe(() =>
    {
        if (!Track(result.Peripheral).Sighted(result, Options.ScanRepeatInterval, Options.ScanRssiDelta))
            return;

        var ad = result.AdvertisementData;
        var detail = ad?.ServiceUuids is { Length: > 0 } uuids
            ? $"rssi {result.Rssi}, services {string.Join(",", uuids)}"
            : $"rssi {result.Rssi}";
        Publish("scan", result.Peripheral, ad?.LocalName, rssi: result.Rssi, detail: detail);
    });

    // ---- Connections

    internal void ConnectRequested(IPeripheral peripheral, ConnectionConfig? config) => Safe(() =>
    {
        Track(peripheral);
        Publish("connect", peripheral, null, detail: config is null ? null : config.AutoConnect ? "autoConnect" : "direct");
    });

    internal void DisconnectRequested(IPeripheral peripheral) => Safe(() =>
    {
        Track(peripheral);
        Publish("disconnect", peripheral, null);
    });

    internal void ConnectionFailed(IPeripheral peripheral, Exception ex) => Safe(() =>
    {
        Track(peripheral);
        Publish("connectFailed", peripheral, null, detail: Describe.Error(ex));
    });

    internal void StatusChanged(IPeripheral peripheral, ConnectionState state) => Safe(() =>
    {
        if (Track(peripheral).StatusChanged(state))
            Publish("status", peripheral, null, detail: state.ToString());
    });

    // ---- What Shiny tells IBleDelegate

    internal void AdapterStateChanged(AccessState state) => Safe(() => Publish("adapter", null, null, detail: state.ToString()));

    internal void DelegatePeripheralState(IPeripheral peripheral) => Safe(() =>
    {
        Track(peripheral);
        Publish("delegateStatus", peripheral, null, detail: peripheral.Status.ToString());
    });

    internal void NativeObjectLoaded(object native) => Safe(() => Publish("nativeLoaded", null, null, detail: Describe.TypeName(native.GetType())));

    // ---- GATT traffic seen by a wrapped peripheral

    internal void Characteristic(IPeripheral peripheral, BleCharacteristicResult result) => Safe(() =>
    {
        Track(peripheral).Count(result.Event);
        var kind = result.Event switch
        {
            BleCharacteristicEvent.Read => "read",
            BleCharacteristicEvent.Write => "write",
            BleCharacteristicEvent.WriteWithoutResponse => "writeNoResponse",
            BleCharacteristicEvent.Notification => "notify",
            _ => result.Event.ToString()
        };
        Publish(
            kind,
            peripheral,
            null,
            service: result.Characteristic.Service.Uuid,
            characteristic: result.Characteristic.Uuid,
            value: Value(result.Data),
            detail: Length(result.Data));
    });

    internal void Descriptor(IPeripheral peripheral, string kind, BleDescriptorResult result) => Safe(() =>
    {
        Track(peripheral);
        Publish(
            kind,
            peripheral,
            null,
            service: result.Descriptor.Characteristic.Service.Uuid,
            characteristic: result.Descriptor.Characteristic.Uuid,
            value: Value(result.Data),
            detail: $"descriptor {result.Descriptor.Uuid}, {Length(result.Data) ?? "no value"}");
    });

    internal void Feature(IPeripheral peripheral, string kind, string detail) => Safe(() =>
    {
        Track(peripheral);
        Publish(kind, peripheral, null, detail: detail);
    });

    internal void OperationFailed(IPeripheral peripheral, string operation, string? service, string? characteristic, Exception ex) => Safe(() =>
    {
        Track(peripheral);
        Publish("error", peripheral, null, service: service, characteristic: characteristic, detail: $"{operation}: {Describe.Error(ex)}");
    });

    // ---- Peripherals

    internal void Seen(IPeripheral peripheral, string? unwrappedReason = null) => Safe(() =>
    {
        var known = Track(peripheral);
        if (unwrappedReason is not null)
            known.Unwrapped = unwrappedReason;
    });

    internal IReadOnlyList<BlePeripheralInfo> GetPeripherals(bool connectedOnly, string? name)
    {
        List<KnownPeripheral> snapshot;
        lock (gate)
            snapshot = peripherals.Values.ToList();

        return snapshot
            .Select(p => p.ToInfo())
            .Where(p => !connectedOnly || p.Status == nameof(ConnectionState.Connected))
            .Where(p => p.Name.Matches(name) || p.Uuid.Matches(name))
            .OrderByDescending(p => p.Status == nameof(ConnectionState.Connected))
            .ThenByDescending(p => p.LastSeen)
            .ToList();
    }

    KnownPeripheral Track(IPeripheral peripheral)
    {
        lock (gate)
        {
            if (!peripherals.TryGetValue(peripheral.Uuid, out var known))
            {
                known = new KnownPeripheral(peripheral);
                peripherals[peripheral.Uuid] = known;
            }
            else if (peripheral is MonitoredPeripheral && known.Peripheral is not MonitoredPeripheral)
            {
                // Prefer the wrapper: its status is the same and the app holds it.
                known.Peripheral = peripheral;
            }
            return known;
        }
    }

    // ---- The operation queue

    internal long OperationQueued()
    {
        Interlocked.Increment(ref waiting);
        return System.Diagnostics.Stopwatch.GetTimestamp();
    }

    internal long OperationStarted()
    {
        Interlocked.Decrement(ref waiting);
        Interlocked.Increment(ref inFlight);
        return System.Diagnostics.Stopwatch.GetTimestamp();
    }

    internal void OperationFinished(string? caller, long queuedAt, long? startedAt, Exception? exception) => Safe(() =>
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        if (startedAt is null)
            Interlocked.Decrement(ref waiting);
        else
            Interlocked.Decrement(ref inFlight);

        var wait = System.Diagnostics.Stopwatch.GetElapsedTime(queuedAt, startedAt ?? now);
        TimeSpan? run = startedAt is { } started ? System.Diagnostics.Stopwatch.GetElapsedTime(started, now) : null;
        var outcome = exception switch
        {
            null => "ok",
            OperationCanceledException or TimeoutException when startedAt is null => "cancelledWaiting",
            OperationCanceledException => "cancelled",
            TimeoutException => "timeout",
            _ => "error"
        };
        var operation = new BleOperation(
            caller ?? "(unknown)",
            DateTimeOffset.UtcNow,
            Describe.Milliseconds(wait),
            run is null ? null : Describe.Milliseconds(run.Value),
            outcome,
            Describe.Error(exception));

        lock (gate)
        {
            operations.Enqueue(operation);
            while (operations.Count > Math.Max(1, Options.OperationCapacity))
                operations.Dequeue();

            if (!totals.TryGetValue(operation.Caller, out var total))
                totals[operation.Caller] = total = new OperationTotals();
            total.Add(operation);
        }
    });

    internal BleOperations GetOperations(string? caller, bool failedOnly, int limit)
    {
        lock (gate)
        {
            var recent = operations
                .Reverse()
                .Where(o => o.Caller.Matches(caller))
                .Where(o => !failedOnly || o.Outcome != "ok")
                .Take(Math.Clamp(limit, 1, Math.Max(1, Options.OperationCapacity)))
                .ToList();
            var byCaller = totals
                .Where(t => t.Key.Matches(caller))
                .Select(t => t.Value.Summarize(t.Key))
                .OrderByDescending(t => t.Count)
                .ToList();
            return new BleOperations(QueueTraced, Volatile.Read(ref waiting), Volatile.Read(ref inFlight), byCaller, recent);
        }
    }

    internal (int Count, int Failed) OperationCounts
    {
        get
        {
            lock (gate)
                return (totals.Values.Sum(t => t.Count), totals.Values.Sum(t => t.Failed));
        }
    }

    internal int Waiting => Volatile.Read(ref waiting);

    internal int InFlight => Volatile.Read(ref inFlight);

    /// <summary>Forgets peripherals and operations and empties the event buffer.</summary>
    internal void Clear()
    {
        lock (gate)
        {
            peripherals.Clear();
            operations.Clear();
            totals.Clear();
        }
        Events.Clear();
    }

    // ---- Helpers

    void Publish(
        string kind,
        IPeripheral? peripheral,
        string? fallbackName,
        string? service = null,
        string? characteristic = null,
        string? value = null,
        int? rssi = null,
        string? detail = null)
        => Events.Publish(new BleEvent(kind, peripheral?.Uuid, SafeName(peripheral) ?? fallbackName, service, characteristic, value, rssi, detail));

    string? Value(byte[]? data)
    {
        if (data is null || !Options.CaptureValues)
            return null;

        var max = Math.Max(1, Options.MaxValueBytes);
        return data.Length <= max
            ? Convert.ToHexString(data)
            : Convert.ToHexString(data, 0, max) + "…";
    }

    static string? Length(byte[]? data) => data is null ? null : $"{data.Length} bytes";

    static string? SafeName(IPeripheral? peripheral)
    {
        try
        {
            return peripheral?.Name;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Recording must never break the app's call.</summary>
    static void Safe(Action record)
    {
        try
        {
            record();
        }
        catch
        {
            // A recorder failure is not the app's problem.
        }
    }

    sealed class KnownPeripheral(IPeripheral peripheral)
    {
        readonly object gate = new();
        DateTimeOffset lastSeen = DateTimeOffset.UtcNow;
        DateTimeOffset lastReported = DateTimeOffset.MinValue;
        int? rssi;
        int? reportedRssi;
        IAdvertisementData? advertisement;
        ConnectionState? lastState;
        int reads;
        int writes;
        int notifications;

        public IPeripheral Peripheral { get; set; } = peripheral;

        public string? Unwrapped { get; set; }

        public bool Sighted(ScanResult result, TimeSpan repeat, int rssiDelta)
        {
            lock (gate)
            {
                var now = DateTimeOffset.UtcNow;
                lastSeen = now;
                rssi = result.Rssi;
                advertisement = result.AdvertisementData;

                var report = reportedRssi is null
                    || now - lastReported >= repeat
                    || Math.Abs(result.Rssi - reportedRssi.Value) >= rssiDelta;
                if (report)
                {
                    lastReported = now;
                    reportedRssi = result.Rssi;
                }
                return report;
            }
        }

        public bool StatusChanged(ConnectionState state)
        {
            lock (gate)
            {
                // The first value a status subscription delivers is the current state, not a change.
                var changed = lastState is not null && lastState != state;
                lastState = state;
                lastSeen = DateTimeOffset.UtcNow;
                return changed;
            }
        }

        public void Count(BleCharacteristicEvent kind)
        {
            lock (gate)
            {
                lastSeen = DateTimeOffset.UtcNow;
                switch (kind)
                {
                    case BleCharacteristicEvent.Read:
                        reads++;
                        break;
                    case BleCharacteristicEvent.Write:
                    case BleCharacteristicEvent.WriteWithoutResponse:
                        writes++;
                        break;
                    case BleCharacteristicEvent.Notification:
                        notifications++;
                        break;
                }
            }
        }

        public BlePeripheralInfo ToInfo()
        {
            lock (gate)
            {
                var ad = advertisement;
                var p = Peripheral;
                return new BlePeripheralInfo(
                    p.Uuid,
                    SafeName(p) ?? ad?.LocalName,
                    Read(() => p.Status.ToString()) ?? "Unknown",
                    Read(() => (int?)p.Mtu),
                    rssi,
                    lastSeen,
                    ad?.IsConnectable,
                    ad?.ServiceUuids,
                    ad?.ManufacturerData?.CompanyId,
                    ad?.TxPower,
                    reads,
                    writes,
                    notifications,
                    p is MonitoredPeripheral,
                    Unwrapped);
            }
        }

        static T? Read<T>(Func<T> read)
        {
            try
            {
                return read();
            }
            catch
            {
                return default;
            }
        }
    }

    sealed class OperationTotals
    {
        public int Count;
        public int Failed;
        double totalWait;
        double maxWait;
        double totalRun;
        double maxRun;
        int runs;
        DateTimeOffset lastAt;
        string? lastError;

        public void Add(BleOperation operation)
        {
            Count++;
            if (operation.Outcome != "ok")
            {
                Failed++;
                lastError = operation.Error ?? operation.Outcome;
            }
            totalWait += operation.WaitMs;
            maxWait = Math.Max(maxWait, operation.WaitMs);
            if (operation.RunMs is { } run)
            {
                runs++;
                totalRun += run;
                maxRun = Math.Max(maxRun, run);
            }
            lastAt = operation.At;
        }

        public BleOperationTotals Summarize(string caller) => new(
            caller,
            Count,
            Failed,
            Math.Round(totalWait / Math.Max(1, Count), 2),
            Math.Round(maxWait, 2),
            Math.Round(totalRun / Math.Max(1, runs), 2),
            Math.Round(maxRun, 2),
            lastAt,
            lastError);
    }
}

/// <summary>One entry in the <c>events</c> stream.</summary>
/// <param name="Kind">
/// <c>scanStart</c>, <c>scan</c>, <c>scanStop</c>, <c>scanError</c>; <c>connect</c>, <c>disconnect</c>,
/// <c>status</c>, <c>connectFailed</c>; <c>read</c>, <c>write</c>, <c>writeNoResponse</c>, <c>notify</c>,
/// <c>descriptorRead</c>, <c>descriptorWrite</c>, <c>mtu</c>, <c>pairing</c>, <c>l2cap</c>, <c>error</c>;
/// and from Shiny's delegate callbacks, <c>adapter</c> and <c>delegateStatus</c>; <c>nativeLoaded</c>
/// when the platform Bluetooth object is created.
/// </param>
/// <param name="Peripheral">The peripheral's UUID.</param>
/// <param name="Name">The peripheral's name, when known.</param>
/// <param name="Service">Service UUID for GATT events.</param>
/// <param name="Characteristic">Characteristic UUID for GATT events.</param>
/// <param name="Value">The value in hex, cut at the configured length; null when value capture is off.</param>
/// <param name="Rssi">Signal strength for scan events.</param>
/// <param name="Detail">Readable summary: the new connection state, the value length, the error.</param>
public sealed record BleEvent(
    string Kind,
    string? Peripheral,
    string? Name,
    string? Service,
    string? Characteristic,
    string? Value,
    int? Rssi,
    string? Detail);

/// <summary>One entry in the result of the <c>peripherals</c> tool.</summary>
/// <param name="Uuid">The peripheral's UUID.</param>
/// <param name="Name">Its name, or the advertised local name.</param>
/// <param name="Status">Its connection state now.</param>
/// <param name="Mtu">Its MTU now.</param>
/// <param name="Rssi">The last signal strength seen in a scan.</param>
/// <param name="LastSeen">When the plugin last saw activity from it.</param>
/// <param name="IsConnectable">From its last advertisement.</param>
/// <param name="ServiceUuids">Services in its last advertisement.</param>
/// <param name="ManufacturerCompanyId">Manufacturer id in its last advertisement.</param>
/// <param name="TxPower">Transmit power in its last advertisement.</param>
/// <param name="Reads">Characteristic reads seen.</param>
/// <param name="Writes">Characteristic writes seen.</param>
/// <param name="Notifications">Notifications received.</param>
/// <param name="Wrapped">True when the app holds the plugin's recording wrapper, so its GATT traffic is in the feed.</param>
/// <param name="Unwrapped">Why the peripheral was not wrapped, when it was not.</param>
public sealed record BlePeripheralInfo(
    string Uuid,
    string? Name,
    string Status,
    int? Mtu,
    int? Rssi,
    DateTimeOffset LastSeen,
    bool? IsConnectable,
    string[]? ServiceUuids,
    ushort? ManufacturerCompanyId,
    int? TxPower,
    int Reads,
    int Writes,
    int Notifications,
    bool Wrapped,
    string? Unwrapped);

/// <summary>One GATT operation that went through Shiny's operation queue.</summary>
/// <param name="Caller">The Shiny method that queued it, e.g. <c>ReadCharacteristic</c> or <c>WriteDescriptor</c>.</param>
/// <param name="At">When it finished.</param>
/// <param name="WaitMs">Time spent waiting for the queue, behind other operations.</param>
/// <param name="RunMs">Time spent running, once it had the queue; null when it never started.</param>
/// <param name="Outcome"><c>ok</c>, <c>error</c>, <c>timeout</c>, <c>cancelled</c>, or <c>cancelledWaiting</c> when it gave up before it started.</param>
/// <param name="Error">The exception, when it failed.</param>
public sealed record BleOperation(string Caller, DateTimeOffset At, double WaitMs, double? RunMs, string Outcome, string? Error);

/// <summary>Totals for one kind of GATT operation.</summary>
public sealed record BleOperationTotals(
    string Caller,
    int Count,
    int Failed,
    double AverageWaitMs,
    double MaxWaitMs,
    double AverageRunMs,
    double MaxRunMs,
    DateTimeOffset LastAt,
    string? LastError);

/// <summary>Result of the <c>operations</c> tool.</summary>
/// <param name="Traced">False when the app's operation queue is not traced, so the lists are empty.</param>
/// <param name="Waiting">Operations waiting for the queue now.</param>
/// <param name="Running">Operations running now (Shiny runs one at a time).</param>
/// <param name="ByCaller">Totals per kind of operation, most frequent first.</param>
/// <param name="Recent">Recent operations, newest first.</param>
public sealed record BleOperations(
    bool Traced,
    int Waiting,
    int Running,
    IReadOnlyList<BleOperationTotals> ByCaller,
    IReadOnlyList<BleOperation> Recent);
