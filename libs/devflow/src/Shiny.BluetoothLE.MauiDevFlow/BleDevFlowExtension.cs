using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.BluetoothLE.Intrastructure;
using Shiny.MauiDevFlow;

namespace Shiny.BluetoothLE.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.BluetoothLE. Registered by
/// <see cref="BleDevFlowServiceCollectionExtensions.AddShinyBluetoothLEDevFlow"/>.
/// </summary>
public sealed class BleDevFlowExtension(BleDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.BluetoothLE: adapter state, the peripherals the app has used, every GATT operation with how long it waited for and ran on Shiny's operation queue, and a live feed of scans, connections, reads, writes and notifications.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.ble";

    const string Category = "bluetooth";

    /// <summary>Tools are published to MCP as <c>ext_ble_*</c>.</summary>
    public override string? ToolPrefix => "ble";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Bluetooth access (read, never requested), whether a scan is running, the platform manager and whether its native object exists yet, how many peripherals the app has seen and has connected, operation queue totals, and which parts of the app's Bluetooth use the plugin can see (monitored, queueTraced, delegateObserved). Start here; if monitored or queueTraced is false, the warnings say how to fix the registration.",
            "GET",
            "/status",
            Tool.Sync(_ => GetStatus()),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "peripherals",
            "Peripherals the app has scanned, connected to or exchanged data with: UUID, name, connection state now, MTU, last signal strength, advertised services, and counts of reads, writes and notifications. Connected ones first. Use the UUID to filter the events stream.",
            "GET",
            "/peripherals",
            Tool.Sync(request => recorder.GetPeripherals(request.GetBool("connectedOnly"), request.GetString("name"))),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "connectedOnly": { "type": "boolean", "description": "Only peripherals connected right now." },
                    "name": { "type": "string", "description": "Only peripherals whose name or UUID contains this text (case-insensitive)." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "operations",
            "GATT operations that went through Shiny's operation queue, which runs them one at a time: totals per Shiny method (ReadCharacteristic, WriteCharacteristic or on Apple WriteWithResponse, ReadDescriptor, ReadRssi, ...) with average and worst wait and run times, the operations waiting and running now, and the most recent operations with their outcome. A long wait means operations are queued behind a slow one; a long run means the peripheral is slow to answer. The queue does not know the peripheral or characteristic; match times with read/write events in the events stream.",
            "GET",
            "/operations",
            Tool.Sync(request => recorder.GetOperations(
                request.GetString("caller"),
                request.GetBool("failedOnly"),
                request.GetInt("limit", 50))),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "caller": { "type": "string", "description": "Only operations whose Shiny method contains this text, e.g. Write." },
                    "failedOnly": { "type": "boolean", "description": "Only operations that failed, timed out or were cancelled." },
                    "limit": { "type": "integer", "description": "How many recent operations to return. Defaults to 50." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "clear",
            "Forgets the peripherals and operations seen so far and empties the event feed. Bluetooth itself is not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "events",
            "Scans (repeat advertisements from one device are thinned out), connection requests and state changes, characteristic reads, writes and notifications and descriptor reads and writes with values in hex, MTU, pairing and L2CAP, failures, and the adapter and peripheral changes Shiny delivers to the app's IBleDelegate.",
            recorder.Events,
            ["kind", "name", "characteristic", "value", "detail"]);
    }

    /// <inheritdoc />
    protected override Task StartAsync(IDevFlowExtensionContext context, CancellationToken cancellationToken)
    {
        foreach (var warning in Warnings())
            context.Logger.LogWarning("{Warning}", warning);
        return Task.CompletedTask;
    }

    internal BleStatus GetStatus()
    {
        var errors = new List<string>();
        var manager = services.GetService<IBleManager>();
        var inner = manager is MonitoredBleManager monitored ? monitored.Inner : manager;

        AccessState? access = null;
        bool? scanning = null;
        int? connected = null;
        string? native = null;
        if (inner is not null)
        {
            try
            {
                access = inner.CurrentAccess;
            }
            catch (Exception ex)
            {
                errors.Add($"access: {Describe.Error(ex)}");
            }
            try
            {
                scanning = inner.IsScanning;
            }
            catch (Exception ex)
            {
                errors.Add($"isScanning: {Describe.Error(ex)}");
            }
            try
            {
                connected = inner.GetConnectedPeripherals().Count();
            }
            catch (Exception ex)
            {
                errors.Add($"connected: {Describe.Error(ex)}");
            }
            try
            {
                // Reading it never creates the native object.
                native = inner.GetNativeObject() is { } obj ? Describe.TypeName(obj.GetType()) : null;
            }
            catch (Exception ex)
            {
                errors.Add($"nativeObject: {Describe.Error(ex)}");
            }
        }

        var queue = services.GetService<IOperationQueue>();
        var (operations, failed) = recorder.OperationCounts;

        return new BleStatus(
            manager is not null,
            inner is null ? null : Describe.TypeName(inner.GetType()),
            access,
            scanning,
            native,
            manager is MonitoredBleManager,
            queue is TracingOperationQueue,
            queue is TracingOperationQueue traced ? Describe.TypeName(traced.Inner.GetType()) : queue is null ? null : Describe.TypeName(queue.GetType()),
            recorder.DelegateObserved,
            services.GetServices<IBleDelegate>().Where(d => d is not DevFlowBleDelegate).Select(d => Describe.TypeName(d.GetType())).ToList(),
            recorder.KnownPeripheralCount,
            connected,
            recorder.UnwrappedPeripheralCount,
            operations,
            failed,
            recorder.Waiting,
            recorder.InFlight,
            recorder.Events.LastSequence,
            Warnings(),
            errors);
    }

    List<string> Warnings()
    {
        var warnings = new List<string>();
        var manager = services.GetService<IBleManager>();
        if (manager is null)
            warnings.Add("No IBleManager is registered. Call services.AddBluetoothLE() (on plain .NET it registers nothing outside a browser).");
        else if (manager is not MonitoredBleManager)
            warnings.Add("IBleManager is not monitored, so scans, connection requests and GATT values are not recorded. Call AddShinyBluetoothLEDevFlow() after AddBluetoothLE().");
        if (services.GetService<IOperationQueue>() is not TracingOperationQueue)
            warnings.Add("Shiny's operation queue is not traced, so the operations tool is empty. Something replaced IOperationQueue after AddShinyBluetoothLEDevFlow().");
        if (!recorder.DelegateObserved && services.GetServices<IBleDelegate>().Any())
            warnings.Add("The app's IBleDelegate was registered after AddShinyBluetoothLEDevFlow(), so adapter changes and background reconnects are not recorded. Call it after AddBluetoothLE<TDelegate>().");
        return warnings;
    }
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="ManagerRegistered">True when the app registered an <see cref="IBleManager"/>.</param>
/// <param name="Manager">The platform manager's type.</param>
/// <param name="Access">Bluetooth access, as Shiny reports it without asking.</param>
/// <param name="IsScanning">Whether a scan is running.</param>
/// <param name="NativeObject">The platform object's type (<c>CBCentralManager</c>, <c>BluetoothManager</c>, ...), null until the platform creates it.</param>
/// <param name="Monitored">True when the manager is decorated, so scans and peripherals are recorded.</param>
/// <param name="QueueTraced">True when Shiny's operation queue is traced, so the <c>operations</c> tool has data.</param>
/// <param name="OperationQueue">The app's operation queue type.</param>
/// <param name="DelegateObserved">True when the plugin observes the delegate callbacks (adapter state, background reconnects).</param>
/// <param name="AppDelegates">The app's <see cref="IBleDelegate"/>s.</param>
/// <param name="KnownPeripherals">Peripherals seen so far.</param>
/// <param name="ConnectedPeripherals">Peripherals the platform reports connected now.</param>
/// <param name="UnwrappedPeripherals">Peripherals handed to the app unwrapped, whose GATT values are not recorded.</param>
/// <param name="Operations">GATT operations recorded through the queue.</param>
/// <param name="FailedOperations">How many of them failed, timed out or were cancelled.</param>
/// <param name="OperationsWaiting">Operations waiting for the queue now.</param>
/// <param name="OperationsRunning">Operations running now.</param>
/// <param name="EventsPublished">Sequence number of the last event.</param>
/// <param name="Warnings">Registration problems that hide part of the app's Bluetooth use, with the fix.</param>
/// <param name="Errors">Anything that could not be read.</param>
public sealed record BleStatus(
    bool ManagerRegistered,
    string? Manager,
    AccessState? Access,
    bool? IsScanning,
    string? NativeObject,
    bool Monitored,
    bool QueueTraced,
    string? OperationQueue,
    bool DelegateObserved,
    IReadOnlyList<string> AppDelegates,
    int KnownPeripherals,
    int? ConnectedPeripherals,
    int UnwrappedPeripherals,
    int Operations,
    int FailedOperations,
    int OperationsWaiting,
    int OperationsRunning,
    long EventsPublished,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors);
