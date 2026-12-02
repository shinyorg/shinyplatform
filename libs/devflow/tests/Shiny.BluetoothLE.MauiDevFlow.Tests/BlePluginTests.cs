using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Shiny.BluetoothLE;
using Shiny.BluetoothLE.Intrastructure;
using Shiny.BluetoothLE.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

public class BlePluginTests
{
    const string Ns = BleDevFlowExtension.ExtensionNamespace;
    const string HeartUuid = "11111111-2222-3333-4444-555555555555";

    [Fact]
    public async Task AppActivity_IsVisibleThroughTheAgent()
    {
        await using var app = Start();
        var heart = app.Add(q => new FakePeripheral(HeartUuid, "Heart Monitor", q));

        // What an app does: scan, connect, read, subscribe, write.
        var results = new List<ScanResult>();
        using (app.Ble.Scan().Subscribe(results.Add))
        {
            app.Fake.Advertise(heart, rssi: -60);
            app.Fake.Advertise(heart, rssi: -61); // thinned out: same device, same signal
        }
        var peripheral = Assert.IsAssignableFrom<MonitoredPeripheral>(results[0].Peripheral);
        Assert.Same(heart, peripheral.Inner);
        peripheral.Connect(new ConnectionConfig(AutoConnect: false));
        heart.SetStatus(ConnectionState.Connected);
        await peripheral.ReadCharacteristic("180d", "2a38");
        using (peripheral.NotifyCharacteristic("180d", "2a37").Subscribe())
            heart.Notify("2a37", [0x06, 0x48]);
        await peripheral.WriteCharacteristic("180d", "2a39", [0x01]);
        await peripheral.ReadDescriptor("180d", "2a37", "2902");

        var extension = await app.Host.GetExtensionAsync(Ns);
        Assert.Equal("ble", extension.ToolPrefix);
        Assert.Equal(["status", "peripherals", "operations", "clear", "events"], extension.Tools.Select(t => t.Name));

        var events = await app.Host.ReadStreamAsync(Ns, "events");
        Assert.Equal(
            ["scanStart", "scan", "scanStop", "connect", "status", "read", "notify", "write", "descriptorRead"],
            events.Select(e => e.Str("kind")));
        Assert.Equal("direct", events[3].Str("detail"));
        Assert.Equal("Connected", events[4].Str("detail"));
        var notify = events[6];
        Assert.Equal("0648", notify.Str("value"));
        Assert.Equal("Heart Monitor", notify.Str("name"));
        Assert.Equal("2a37", notify.Str("characteristic"));
        Assert.Equal("0100", events[8].Str("value"));
        Assert.Contains("descriptor 2902", events[8].Str("detail"));

        var status = await app.Host.CallAsync(Ns, "status");
        Assert.True(status.GetProperty("monitored").GetBoolean());
        Assert.True(status.GetProperty("queueTraced").GetBoolean());
        Assert.Equal(nameof(SemaphoreOperationQueue), status.Str("operationQueue"));
        Assert.Equal(nameof(FakeBleManager), status.Str("manager"));
        Assert.Equal("available", status.Str("access"));
        Assert.Equal(1, status.GetProperty("knownPeripherals").GetInt32());
        Assert.Equal(1, status.GetProperty("connectedPeripherals").GetInt32());
        Assert.Equal(3, status.GetProperty("operations").GetInt32());
        Assert.Equal(0, status.GetProperty("warnings").GetArrayLength());

        var listed = Assert.Single((await app.Host.CallAsync(Ns, "peripherals", new { connectedOnly = true })).EnumerateArray());
        Assert.Equal("Heart Monitor", listed.Str("name"));
        Assert.Equal(-61, listed.GetProperty("rssi").GetInt32()); // the latest signal, though its event was thinned out
        Assert.Equal(1, listed.GetProperty("reads").GetInt32());
        Assert.Equal(1, listed.GetProperty("writes").GetInt32());
        Assert.Equal(1, listed.GetProperty("notifications").GetInt32());
        Assert.True(listed.GetProperty("wrapped").GetBoolean());
    }

    [Fact]
    public async Task Operations_HaveShinysCallerNames_AndTimings()
    {
        await using var app = Start();
        var heart = app.Add(q => new FakePeripheral(HeartUuid, "Heart Monitor", q));
        var peripheral = app.Ble.GetKnownPeripheral(HeartUuid)!;

        await peripheral.ReadCharacteristic("180d", "2a38");
        await peripheral.WriteCharacteristic("180d", "2a39", [0x01], withResponse: false);
        await peripheral.ReadRssi();

        var operations = await app.Host.CallAsync(Ns, "operations");
        Assert.True(operations.GetProperty("traced").GetBoolean());
        Assert.Equal(
            ["ReadRssi", "WriteCharacteristic", "ReadCharacteristic"],
            operations.GetProperty("recent").EnumerateArray().Select(o => o.Str("caller")));
        Assert.All(operations.GetProperty("recent").EnumerateArray(), o =>
        {
            Assert.Equal("ok", o.Str("outcome"));
            Assert.True(o.GetProperty("waitMs").GetDouble() >= 0);
            Assert.True(o.GetProperty("runMs").GetDouble() >= 0);
        });
        Assert.Equal(3, operations.GetProperty("byCaller").GetArrayLength());

        var writes = await app.Host.CallAsync(Ns, "operations", new { caller = "write" });
        Assert.Equal("WriteCharacteristic", Assert.Single(writes.GetProperty("recent").EnumerateArray()).Str("caller"));
    }

    [Fact]
    public async Task Operations_ShowAnOperationWaitingBehindASlowOne()
    {
        await using var app = Start();
        var heart = app.Add(q => new FakePeripheral(HeartUuid, "Heart Monitor", q));
        var peripheral = app.Ble.GetKnownPeripheral(HeartUuid)!;

        heart.ReadGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var slowRead = peripheral.ReadCharacteristic("180d", "2a38").ToTask();
        var write = peripheral.WriteCharacteristic("180d", "2a39", [0x02]).ToTask();

        // While the read holds Shiny's queue, the write waits behind it.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        JsonElement status;
        while (true)
        {
            status = await app.Host.CallAsync(Ns, "status");
            if (status.GetProperty("operationsWaiting").GetInt32() == 1 || DateTime.UtcNow > deadline)
                break;
            await Task.Delay(10);
        }
        Assert.Equal(1, status.GetProperty("operationsWaiting").GetInt32());
        Assert.Equal(1, status.GetProperty("operationsRunning").GetInt32());

        await Task.Delay(60);
        heart.ReadGate.SetResult();
        await slowRead;
        await write;

        var recent = (await app.Host.CallAsync(Ns, "operations")).GetProperty("recent").EnumerateArray().ToList();
        var read = recent.Single(o => o.Str("caller") == "ReadCharacteristic");
        var queuedWrite = recent.Single(o => o.Str("caller") == "WriteCharacteristic");
        Assert.True(read.GetProperty("runMs").GetDouble() >= 50, read.GetRawText());
        Assert.True(queuedWrite.GetProperty("waitMs").GetDouble() >= 50, queuedWrite.GetRawText());

        var after = await app.Host.CallAsync(Ns, "status");
        Assert.Equal(0, after.GetProperty("operationsWaiting").GetInt32());
        Assert.Equal(0, after.GetProperty("operationsRunning").GetInt32());
    }

    [Fact]
    public async Task FailedOperations_AreRecorded_AndStillReachTheApp()
    {
        await using var app = Start();
        app.Add(q => new FakePeripheral(HeartUuid, "Heart Monitor", q));
        var peripheral = app.Ble.GetKnownPeripheral(HeartUuid)!;

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await peripheral.ReadCharacteristic("180d", "dead"));

        var error = Assert.Single(await app.Host.ReadStreamAsync(Ns, "events"));
        Assert.Equal("error", error.Str("kind"));
        Assert.Equal("dead", error.Str("characteristic"));
        Assert.Equal("read: InvalidOperationException: no such characteristic", error.Str("detail"));

        var failed = await app.Host.CallAsync(Ns, "operations", new { failedOnly = true });
        var operation = Assert.Single(failed.GetProperty("recent").EnumerateArray());
        Assert.Equal("ReadCharacteristic", operation.Str("caller"));
        Assert.Equal("error", operation.Str("outcome"));
        Assert.Equal("InvalidOperationException: no such characteristic", operation.Str("error"));
        Assert.Equal(1, (await app.Host.CallAsync(Ns, "status")).GetProperty("failedOperations").GetInt32());
    }

    [Fact]
    public void Peripherals_KeepTheOptionalInterfacesShinyShips()
    {
        using var app = Start();
        app.Add(q => new AndroidPeripheral("a", "Android", q));
        app.Add(q => new ApplePeripheral("b", "Apple", q));
        app.Add(q => new FakePeripheral("c", "Browser", q));

        var android = app.Ble.GetKnownPeripheral("a")!;
        Assert.IsAssignableFrom<MonitoredPeripheral>(android);
        Assert.True(android.CanRequestMtu());
        Assert.True(android.IsPairingRequestsAvailable());
        Assert.True(android.IsL2CapAvailable());
        Assert.NotNull(android.GetNativeObject());

        var apple = app.Ble.GetKnownPeripheral("b")!;
        Assert.IsAssignableFrom<MonitoredPeripheral>(apple);
        Assert.True(apple.IsL2CapAvailable());
        Assert.False(apple.CanRequestMtu());
        Assert.False(apple.IsPairingRequestsAvailable());
        Assert.NotNull(apple.GetNativeObject());

        var browser = app.Ble.GetKnownPeripheral("c")!;
        Assert.IsAssignableFrom<MonitoredPeripheral>(browser);
        Assert.False(browser.IsL2CapAvailable());
        Assert.Null(browser.GetNativeObject());

        // The same wrapper every time, so the app can compare peripherals by reference.
        Assert.Same(android, app.Ble.GetKnownPeripheral("a"));
    }

    [Fact]
    public async Task MtuPairingAndL2Cap_AreRecorded()
    {
        await using var app = Start();
        app.Add(q => new AndroidPeripheral("a", "Android", q));
        var android = app.Ble.GetKnownPeripheral("a")!;

        Assert.Equal(247, await android.TryRequestMtuAsync(512));
        Assert.True(await ((ICanPairPeripherals)android).PairingRequest());
        using var channel = await ((ICanL2Cap)android).OpenL2CapChannel(0x80, secure: true);

        var events = await app.Host.ReadStreamAsync(Ns, "events");
        Assert.Equal(["mtu", "pairing", "l2cap"], events.Select(e => e.Str("kind")));
        Assert.Equal("requested 512, got 247", events[0].Str("detail"));
        Assert.Equal("paired", events[1].Str("detail"));
        Assert.Equal("opened psm 128 (secure), channel chan-1", events[2].Str("detail"));
    }

    [Fact]
    public async Task APeripheralOfAnUnknownShape_IsNotWrapped_ButStillTracked()
    {
        await using var app = Start();
        var odd = app.Add(q => new OddPeripheral("odd", "Odd", q));

        var peripheral = app.Ble.GetKnownPeripheral("odd")!;
        Assert.Same(odd, peripheral);
        Assert.True(peripheral.CanRequestMtu());

        odd.SetStatus(ConnectionState.Connected);
        await peripheral.ReadCharacteristic("180d", "2a38");

        var listed = Assert.Single((await app.Host.CallAsync(Ns, "peripherals")).EnumerateArray());
        Assert.False(listed.GetProperty("wrapped").GetBoolean());
        Assert.Contains("ICanRequestMtu", listed.Str("unwrapped"));
        Assert.Equal("Connected", listed.Str("status"));
        Assert.Equal(1, (await app.Host.CallAsync(Ns, "status")).GetProperty("unwrappedPeripherals").GetInt32());

        // No value without a wrapper, but the state change and the queue's timing are still recorded.
        var evt = Assert.Single(await app.Host.ReadStreamAsync(Ns, "events"));
        Assert.Equal("status", evt.Str("kind"));
        Assert.Equal("ReadCharacteristic", Assert.Single((await app.Host.CallAsync(Ns, "operations")).GetProperty("recent").EnumerateArray()).Str("caller"));
    }

    [Fact]
    public async Task WrapPeripheralsOff_HandsOutShinysPeripherals_AndStillTracesTheQueue()
    {
        await using var app = Start(configure: o => o.WrapPeripherals = false);
        var heart = app.Add(q => new AndroidPeripheral(HeartUuid, "Heart Monitor", q));

        var peripheral = app.Ble.GetKnownPeripheral(HeartUuid)!;
        Assert.Same(heart, peripheral);
        await peripheral.WriteCharacteristic("180d", "2a39", [0x01]);

        Assert.Equal("WriteCharacteristic", Assert.Single((await app.Host.CallAsync(Ns, "operations")).GetProperty("recent").EnumerateArray()).Str("caller"));
        Assert.Equal("WrapPeripherals is off", Assert.Single((await app.Host.CallAsync(Ns, "peripherals")).EnumerateArray()).Str("unwrapped"));
    }

    [Fact]
    public async Task Manager_KeepsItsOptionalInterfaces_AndReportsTheNativeObject()
    {
        await using var app = Start();
        var native = Assert.IsAssignableFrom<INativeBleManager>(app.Ble);
        Assert.Null((await app.Host.CallAsync(Ns, "status")).Str("nativeObject"));

        app.Fake.LoadNative(new Uri("https://example.org"));

        Assert.Same(app.Fake.NativeObject, native.NativeObject);
        Assert.Equal(nameof(Uri), (await app.Host.CallAsync(Ns, "status")).Str("nativeObject"));
        var evt = Assert.Single(await app.Host.ReadStreamAsync(Ns, "events"));
        Assert.Equal("nativeLoaded", evt.Str("kind"));
        Assert.Equal(nameof(Uri), evt.Str("detail"));
    }

    [Fact]
    public void AManagerWithoutOptionalInterfaces_IsNotGivenAny()
    {
        var fake = new FakeBleManager();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IBleManager>(new PlainBleManager(fake));
        services.AddShinyBluetoothLEDevFlow();
        using var provider = services.BuildServiceProvider();

        var manager = provider.GetRequiredService<IBleManager>();
        Assert.IsType<MonitoredBleManager>(manager);
        Assert.False(manager is INativeBleManager);
        Assert.False(manager is ICanViewPairedPeripherals);
    }

    [Fact]
    public async Task TheAppsBleDelegate_IsObserved_WhenItHasOne()
    {
        await using var app = Start(extra: s =>
        {
            s.AddSingleton<AppBleDelegate>();
            s.AddSingleton<IBleDelegate>(sp => sp.GetRequiredService<AppBleDelegate>());
        });

        // What the platform manager does when the adapter turns off, or a peripheral reconnects in the background.
        await app.Host.Services.RunDelegates<IBleDelegate>(d => d.OnAdapterStateChanged(AccessState.Disabled), NullLogger.Instance);
        var heart = app.Add(q => new FakePeripheral(HeartUuid, "Heart Monitor", q));
        heart.SetStatus(ConnectionState.Connected);
        await app.Host.Services.RunDelegates<IBleDelegate>(d => d.OnPeripheralStateChanged(heart), NullLogger.Instance);

        Assert.Equal([AccessState.Disabled], app.Host.Services.GetRequiredService<AppBleDelegate>().AdapterStates);
        var events = await app.Host.ReadStreamAsync(Ns, "events");
        Assert.Equal(["adapter", "delegateStatus"], events.Select(e => e.Str("kind")));
        Assert.Equal("Disabled", events[0].Str("detail"));
        Assert.Equal("Connected", events[1].Str("detail"));
        Assert.Equal("Heart Monitor", events[1].Str("name"));

        var status = await app.Host.CallAsync(Ns, "status");
        Assert.True(status.GetProperty("delegateObserved").GetBoolean());
        Assert.Equal([nameof(AppBleDelegate)], status.GetProperty("appDelegates").EnumerateArray().Select(d => d.GetString()));
    }

    [Fact]
    public async Task AnAppWithoutABleDelegate_IsNotGivenOne()
    {
        // On Apple and Windows, a registered delegate changes how Shiny sets Bluetooth up.
        var services = new ServiceCollection().AddShinyBluetoothLEDevFlow();
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(IBleDelegate));

        await using var app = Start();
        Assert.False((await app.Host.CallAsync(Ns, "status")).GetProperty("delegateObserved").GetBoolean());
    }

    [Fact]
    public async Task RegisteredBeforeAddBluetoothLE_TracesShinysQueue_AndSaysTheManagerIsNotMonitored()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddShinyBluetoothLEDevFlow();
        // What AddBluetoothLE does on a device.
        services.TryAddSingleton<IOperationQueue, SemaphoreOperationQueue>();
        services.AddSingleton<IBleManager>(new FakeBleManager());
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        var queue = Assert.IsType<TracingOperationQueue>(host.Services.GetRequiredService<IOperationQueue>());
        Assert.IsType<SemaphoreOperationQueue>(queue.Inner);
        await queue.QueueToObservable(_ => Task.FromResult(1), "ReadRssi");

        var status = await host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("monitored").GetBoolean());
        Assert.True(status.GetProperty("queueTraced").GetBoolean());
        Assert.Equal(1, status.GetProperty("operations").GetInt32());
        Assert.Contains(status.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("after AddBluetoothLE()"));
    }

    [Fact]
    public async Task RegisteredAfterTheAppsQueue_DecoratesIt()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.TryAddSingleton<IOperationQueue, SemaphoreOperationQueue>();
        services.AddShinyBluetoothLEDevFlow();
        await using var provider = services.BuildServiceProvider();

        var queue = Assert.IsType<TracingOperationQueue>(provider.GetRequiredService<IOperationQueue>());
        Assert.IsType<SemaphoreOperationQueue>(queue.Inner);
        Assert.Same(queue, provider.GetRequiredService<IOperationQueue>());
    }

    [Fact]
    public async Task TheDecoratedManager_IsStillOwnedByTheContainer()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<FakeBleManager>();
        services.AddSingleton<IBleManager>(sp => sp.GetRequiredService<FakeBleManager>());
        services.AddShinyBluetoothLEDevFlow();
        var provider = services.BuildServiceProvider();

        var manager = Assert.IsAssignableFrom<MonitoredBleManager>(provider.GetRequiredService<IBleManager>());
        var fake = provider.GetRequiredService<FakeBleManager>();
        Assert.Same(fake, manager.Inner);

        await provider.DisposeAsync();
        Assert.True(fake.Disposed);
    }

    [Fact]
    public async Task CaptureValuesOff_LeavesTheValuesOut()
    {
        await using var app = Start(configure: o => o.CaptureValues = false);
        app.Add(q => new FakePeripheral(HeartUuid, "Heart Monitor", q));

        await app.Ble.GetKnownPeripheral(HeartUuid)!.WriteCharacteristic("180d", "2a39", [0x01, 0x02]);

        var evt = Assert.Single(await app.Host.ReadStreamAsync(Ns, "events"));
        Assert.Null(evt.Str("value"));
        Assert.Equal("2 bytes", evt.Str("detail"));
    }

    [Fact]
    public async Task Clear_EmptiesThePluginBuffers()
    {
        await using var app = Start();
        var heart = app.Add(q => new FakePeripheral(HeartUuid, "Heart Monitor", q));
        using (app.Ble.Scan().Subscribe())
            app.Fake.Advertise(heart, rssi: -70);
        await app.Ble.GetKnownPeripheral(HeartUuid)!.ReadCharacteristic("180d", "2a38");

        await app.Host.CallAsync(Ns, "clear");

        Assert.Empty(await app.Host.ReadStreamAsync(Ns, "events"));
        Assert.Empty((await app.Host.CallAsync(Ns, "peripherals")).EnumerateArray());
        Assert.Empty((await app.Host.CallAsync(Ns, "operations")).GetProperty("recent").EnumerateArray());
    }

    [Fact]
    public void Registering_Twice_DecoratesOnce()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IBleManager>(new FakeBleManager());
        services.AddShinyBluetoothLEDevFlow().AddShinyBluetoothLEDevFlow();

        Assert.Single(services, d => d.ServiceType == typeof(IBleManager) && !d.IsKeyedService);
        Assert.Single(services, d => d.ServiceType == typeof(IOperationQueue) && !d.IsKeyedService);
    }

    static TestApp Start(Action<BleDevFlowOptions>? configure = null, Action<IServiceCollection>? extra = null)
    {
        var fake = new FakeBleManager();
        var services = new ServiceCollection();
        services.AddLogging();
        // What AddBluetoothLE registers on a device, with a fake standing in for the platform manager.
        services.AddSingleton<IBleManager>(fake);
        services.TryAddSingleton<IOperationQueue, SemaphoreOperationQueue>();
        extra?.Invoke(services);

        // What the app adds in a debug build. The agent finds the plugin in the services.
        services.AddShinyBluetoothLEDevFlow(configure);

        return new TestApp(fake, PluginHost.Start(services.BuildServiceProvider()));
    }

    sealed class TestApp(FakeBleManager fake, PluginHost host) : IAsyncDisposable, IDisposable
    {
        public FakeBleManager Fake => fake;
        public PluginHost Host => host;
        public IBleManager Ble => host.Services.GetRequiredService<IBleManager>();

        /// <summary>A peripheral the platform knows, running its operations through the app's queue.</summary>
        public T Add<T>(Func<IOperationQueue, T> create) where T : FakePeripheral
        {
            var peripheral = create(host.Services.GetRequiredService<IOperationQueue>());
            fake.Known.Add(peripheral);
            return peripheral;
        }

        public ValueTask DisposeAsync() => host.DisposeAsync();

        public void Dispose() => host.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
