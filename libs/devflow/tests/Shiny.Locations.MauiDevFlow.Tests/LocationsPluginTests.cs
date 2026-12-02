using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shiny.Locations;
using Shiny.Locations.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

public class LocationsPluginTests
{
    const string Ns = LocationsDevFlowExtension.ExtensionNamespace;

    static readonly GeofenceRegion Office = new("office", new Position(43.6532, -79.3832), Distance.FromMeters(150));
    static readonly GeofenceRegion Home = new("home", new Position(43.7, -79.4), Distance.FromMeters(100), SingleUse: true) { DwellTime = TimeSpan.FromMinutes(2) };
    static readonly GeofenceRegion ExitOnly = new("parking", new Position(43.65, -79.38), Distance.FromMeters(50), NotifyOnEntry: false);

    [Fact]
    public async Task Status_ReportsEachRegisteredService()
    {
        await using var host = Start();
        await host.Services.GetRequiredService<IGpsManager>().StartListener(GpsRequest.Realtime(true));

        var status = await host.CallAsync(Ns, "status");

        var gps = status.GetProperty("gps");
        Assert.Equal(nameof(FakeGpsManager), gps.Str("manager"));
        Assert.Equal("available", gps.Str("foregroundAccess"));
        Assert.Equal("restricted", gps.Str("backgroundAccess"));
        Assert.Equal("realtime", gps.GetProperty("listener").Str("backgroundMode"));
        Assert.True(gps.GetProperty("listener").GetProperty("requestPreciseAccuracy").GetBoolean());
        Assert.Null(gps.Str("lastReading"));
        Assert.Equal([nameof(AppGpsDelegate)], gps.GetProperty("appDelegates").EnumerateArray().Select(d => d.GetString()));

        var motion = status.GetProperty("motion");
        Assert.True(motion.GetProperty("isListening").GetBoolean());
        Assert.Equal([nameof(AppMotionDelegate)], motion.GetProperty("appDelegates").EnumerateArray().Select(d => d.GetString()));

        var geofencing = status.GetProperty("geofencing");
        Assert.Equal(3, geofencing.GetProperty("monitoredRegions").GetInt32());
        Assert.Equal([nameof(AppGeofenceDelegate)], geofencing.GetProperty("appDelegates").EnumerateArray().Select(d => d.GetString()));
        Assert.Equal(0, status.GetProperty("errors").GetArrayLength());
    }

    [Fact]
    public async Task AGpsOnlyApp_GetsGpsTools_AndClearAnswersForGeofencing()
    {
        await using var host = Start(geofencing: false, motion: false);

        var status = await host.CallAsync(Ns, "status");
        Assert.Equal(JsonValueKind.Object, status.GetProperty("gps").ValueKind);
        Assert.Equal(JsonValueKind.Null, status.GetProperty("geofencing").ValueKind);
        Assert.Equal(JsonValueKind.Null, status.GetProperty("motion").ValueKind);

        await host.CallAsync(Ns, "simulate_reading", new { lat = 1.0, lng = 2.0 });
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "simulate_geofence", new { region = "office" }));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
    }

    [Fact]
    public async Task AGeofencingOnlyApp_Works_WithoutGps()
    {
        await using var host = Start(gps: false, motion: false);

        Assert.Equal(JsonValueKind.Null, (await host.CallAsync(Ns, "status")).GetProperty("gps").ValueKind);
        await host.CallAsync(Ns, "simulate_geofence", new { region = "office" });
        Assert.Equal([(GeofenceState.Entered, "office")], host.Services.GetRequiredService<AppGeofenceDelegate>().Transitions);
    }

    [Fact]
    public async Task ARealReading_SeenByTheEventAndTheDelegates_IsRecordedOnce()
    {
        await using var host = Start();
        var gps = (FakeGpsManager)host.Services.GetRequiredService<IGpsManager>();
        await gps.WaitForSubscriberAsync();

        await gps.Emit(Reading(43.65, -79.38));

        var evt = Assert.Single(await host.ReadStreamAsync(Ns, "events"));
        Assert.Equal("reading", evt.Str("kind"));
        Assert.False(evt.GetProperty("simulated").GetBoolean());
        Assert.Equal("event", evt.Str("source"));
        Assert.Equal(43.65, evt.GetProperty("latitude").GetDouble());
        Assert.Single(host.Services.GetRequiredService<AppGpsDelegate>().Readings);

        var last = (await host.CallAsync(Ns, "status")).GetProperty("gps").GetProperty("lastReading");
        Assert.Equal(-79.38, last.GetProperty("longitude").GetDouble());
    }

    [Fact]
    public async Task AReadingDeliveredOnlyByTheEvent_IsRecorded()
    {
        // On Android, IGpsDelegate only runs while the realtime foreground service does.
        await using var host = Start();
        var gps = (FakeGpsManager)host.Services.GetRequiredService<IGpsManager>();
        await gps.WaitForSubscriberAsync();

        gps.EmitEventOnly(Reading(1, 2));

        Assert.Equal("event", Assert.Single(await host.ReadStreamAsync(Ns, "events")).Str("source"));
        Assert.Empty(host.Services.GetRequiredService<AppGpsDelegate>().Readings);
    }

    [Fact]
    public async Task AReadingDeliveredOnlyToDelegates_IsRecorded()
    {
        // A background launch before the agent subscribes: Shiny calls the delegates.
        await using var host = Start();
        var reading = Reading(5, 6);

        await host.Services.RunDelegates<IGpsDelegate>(d => d.OnReading(reading), Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);

        Assert.Equal("delegate", Assert.Single(await host.ReadStreamAsync(Ns, "events")).Str("source"));
    }

    [Fact]
    public async Task SimulateReading_ReachesTheAppsDelegates_ButNotTheEvent()
    {
        await using var host = Start();
        var gps = (FakeGpsManager)host.Services.GetRequiredService<IGpsManager>();
        await gps.WaitForSubscriberAsync();
        var foreground = new List<GpsReading>();
        gps.GpsReadingReceived += (_, r) => foreground.Add(r);

        var result = await host.CallAsync(Ns, "simulate_reading", new { lat = 37.7749, lng = -122.4194, accuracy = 12.5, speed = 3.2, heading = 270 });

        var reading = Assert.Single(host.Services.GetRequiredService<AppGpsDelegate>().Readings);
        Assert.Equal(37.7749, reading.Position.Latitude);
        Assert.Equal(-122.4194, reading.Position.Longitude);
        Assert.Equal(12.5, reading.PositionAccuracy);
        Assert.Equal(3.2, reading.Speed);
        Assert.Equal(270, reading.Heading);
        Assert.True(DateTimeOffset.UtcNow - reading.Timestamp < TimeSpan.FromMinutes(1));
        Assert.Empty(foreground);

        Assert.Equal(0, result.GetProperty("failed").GetInt32());
        Assert.Equal(nameof(AppGpsDelegate), Assert.Single(result.GetProperty("calls").EnumerateArray()).Str("delegate"));

        var evt = Assert.Single(await host.ReadStreamAsync(Ns, "events"));
        Assert.True(evt.GetProperty("simulated").GetBoolean());
        Assert.Equal("plugin", evt.Str("source"));
        Assert.Equal([nameof(AppGpsDelegate)], evt.GetProperty("delegates").EnumerateArray().Select(d => d.GetString()));

        var readings = await host.CallAsync(Ns, "readings", new { source = "simulated" });
        Assert.True(Assert.Single(readings.GetProperty("gps").EnumerateArray()).GetProperty("simulated").GetBoolean());
        Assert.Empty((await host.CallAsync(Ns, "readings", new { source = "real" })).GetProperty("gps").EnumerateArray());

        // The status shows the last real reading only.
        Assert.Equal(JsonValueKind.Null, (await host.CallAsync(Ns, "status")).GetProperty("gps").GetProperty("lastReading").ValueKind);
    }

    [Fact]
    public async Task SimulateReading_ReportsADelegateThatThrows_AndStillCallsTheOthers()
    {
        await using var host = Start(extra: s => s.AddSingleton<IGpsDelegate, FailingGpsDelegate>());

        var result = await host.CallAsync(Ns, "simulate_reading", new { lat = 1, lng = 1 });

        Assert.Single(host.Services.GetRequiredService<AppGpsDelegate>().Readings);
        Assert.Equal(1, result.GetProperty("failed").GetInt32());
        Assert.Equal("FailingGpsDelegate: InvalidOperationException: bad fix", Assert.Single(await host.ReadStreamAsync(Ns, "events")).Str("error"));
    }

    [Fact]
    public async Task SimulateReading_ValidatesItsInput()
    {
        await using var host = Start();

        var missing = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "simulate_reading", new { lat = 1 }));
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var outOfRange = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "simulate_reading", new { lat = 91, lng = 0 }));
        Assert.Equal(HttpStatusCode.BadRequest, outOfRange.StatusCode);
        Assert.Empty(host.Services.GetRequiredService<AppGpsDelegate>().Readings);
    }

    [Fact]
    public async Task SimulateReading_WithoutAppDelegates_Conflicts()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddShinyLocationsDevFlow();
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "simulate_reading", new { lat = 1, lng = 1 }));

        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
        Assert.Empty(await host.ReadStreamAsync(Ns, "events"));
    }

    [Fact]
    public async Task Regions_ListTheirSettings_StateAndLastTransition()
    {
        await using var host = Start();
        var geofences = (FakeGeofenceManager)host.Services.GetRequiredService<IGeofenceManager>();
        geofences.States["office"] = GeofenceState.Entered;
        geofences.Unanswered.Add("parking");
        await geofences.Fire(GeofenceState.Exited, "home");

        var regions = (await host.CallAsync(Ns, "regions", new { timeoutSeconds = 1 })).EnumerateArray().ToDictionary(r => r.Str("identifier")!);

        var office = regions["office"];
        Assert.Equal("entered", office.Str("state"));
        Assert.Equal(150, office.GetProperty("radiusMeters").GetDouble());
        Assert.Equal(43.6532, office.GetProperty("latitude").GetDouble());
        Assert.Null(office.Str("lastTransition"));

        var home = regions["home"];
        Assert.True(home.GetProperty("singleUse").GetBoolean());
        Assert.Equal("00:02:00", home.Str("dwellTime"));
        Assert.Equal("unknown", home.Str("state"));
        Assert.Equal("exited", home.GetProperty("lastTransition").Str("state"));
        Assert.False(home.GetProperty("lastTransition").GetProperty("simulated").GetBoolean());

        var parking = regions["parking"];
        Assert.Null(parking.Str("state"));
        Assert.Equal("No answer within 1 seconds.", parking.Str("stateError"));
        Assert.False(parking.GetProperty("notifyOnEntry").GetBoolean());

        var withoutState = (await host.CallAsync(Ns, "regions", new { requestState = false })).EnumerateArray();
        Assert.All(withoutState, r => Assert.Null(r.Str("state")));
    }

    [Fact]
    public async Task ARealTransition_IsRecorded()
    {
        await using var host = Start();
        var geofences = (FakeGeofenceManager)host.Services.GetRequiredService<IGeofenceManager>();

        await geofences.Fire(GeofenceState.Entered, "office");

        var evt = Assert.Single(await host.ReadStreamAsync(Ns, "events"));
        Assert.Equal("geofence", evt.Str("kind"));
        Assert.Equal("office", evt.Str("region"));
        Assert.Equal("Entered", evt.Str("state"));
        Assert.False(evt.GetProperty("simulated").GetBoolean());
        Assert.Equal([(GeofenceState.Entered, "office")], host.Services.GetRequiredService<AppGeofenceDelegate>().Transitions);
    }

    [Fact]
    public async Task SimulateGeofence_CallsTheAppsDelegates_AndBypassesSingleUse()
    {
        await using var host = Start();
        var app = host.Services.GetRequiredService<AppGeofenceDelegate>();

        var result = await host.CallAsync(Ns, "simulate_geofence", new { region = "HOME", state = "entered" });
        await host.CallAsync(Ns, "simulate_geofence", new { region = "home", state = "dwelling" });
        await host.CallAsync(Ns, "simulate_geofence", new { region = "home", state = "exited" });

        Assert.Equal([(GeofenceState.Entered, "home"), (GeofenceState.Dwelling, "home"), (GeofenceState.Exited, "home")], app.Transitions);
        Assert.Equal("home", result.Str("region"));
        Assert.Equal("entered", result.Str("state"));
        Assert.Equal(0, result.GetProperty("failed").GetInt32());

        var events = await host.ReadStreamAsync(Ns, "events");
        Assert.Equal(["Entered", "Dwelling", "Exited"], events.Select(e => e.Str("state")));
        Assert.All(events, e => Assert.True(e.GetProperty("simulated").GetBoolean()));

        // A single-use region is still monitored: Shiny's own handling is bypassed.
        var regions = await host.CallAsync(Ns, "regions", new { requestState = false });
        var home = regions.EnumerateArray().Single(r => r.Str("identifier") == "home");
        Assert.Equal("exited", home.GetProperty("lastTransition").Str("state"));
        Assert.True(home.GetProperty("lastTransition").GetProperty("simulated").GetBoolean());
    }

    [Fact]
    public async Task SimulateGeofence_RefusesWhatShinyWouldNotReport_UnlessForced()
    {
        await using var host = Start();
        var app = host.Services.GetRequiredService<AppGeofenceDelegate>();

        var entry = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "simulate_geofence", new { region = "parking", state = "entered" }));
        Assert.Equal(HttpStatusCode.Conflict, entry.StatusCode);
        var dwell = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "simulate_geofence", new { region = "office", state = "dwelling" }));
        Assert.Equal(HttpStatusCode.Conflict, dwell.StatusCode);
        var unknown = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "simulate_geofence", new { region = "mars" }));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        var badState = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "simulate_geofence", new { region = "office", state = "teleported" }));
        Assert.Equal(HttpStatusCode.BadRequest, badState.StatusCode);
        Assert.Empty(app.Transitions);

        await host.CallAsync(Ns, "simulate_geofence", new { region = "parking", state = "entered", force = true });
        Assert.Equal([(GeofenceState.Entered, "parking")], app.Transitions);
    }

    [Fact]
    public async Task StopListener_StopsGps_AndMotionWhenAsked()
    {
        await using var host = Start();
        var gps = host.Services.GetRequiredService<IGpsManager>();
        var motion = host.Services.GetRequiredService<IMotionActivityManager>();
        await gps.StartListener(GpsRequest.Background);

        var result = await host.CallAsync(Ns, "stop_listener");
        Assert.Equal("standard", result.GetProperty("previous").Str("backgroundMode"));
        Assert.Null(result.Str("current"));
        Assert.Null(gps.CurrentListener);
        Assert.True(motion.IsListening);

        var both = await host.CallAsync(Ns, "stop_listener", new { motion = true });
        Assert.Null(both.Str("previous"));
        Assert.True(both.GetProperty("motionWasListening").GetBoolean());
        Assert.False(motion.IsListening);

        var events = await host.ReadStreamAsync(Ns, "events");
        Assert.Equal(["listenerStopped", "listenerStopped"], events.Select(e => e.Str("kind")));
        Assert.Equal("gps: Standard", events[0].Str("detail"));
        Assert.Equal("gps: was not running, motion: stopped", events[1].Str("detail"));
    }

    [Fact]
    public async Task StopMonitoring_OneRegionOrAll()
    {
        await using var host = Start();
        var geofences = host.Services.GetRequiredService<IGeofenceManager>();

        var one = await host.CallAsync(Ns, "stop_monitoring", new { region = "Office" });
        Assert.Equal("office", one.Str("stopped"));
        Assert.Equal(["home", "parking"], one.GetProperty("remaining").EnumerateArray().Select(r => r.GetString()));

        var missing = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "stop_monitoring", new { region = "office" }));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var nothing = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "stop_monitoring"));
        Assert.Equal(HttpStatusCode.BadRequest, nothing.StatusCode);

        var all = await host.CallAsync(Ns, "stop_monitoring", new { all = true });
        Assert.Empty(all.GetProperty("remaining").EnumerateArray());
        Assert.Empty(geofences.GetMonitorRegions());
        Assert.Equal(["monitoringStopped", "monitoringStopped"], (await host.ReadStreamAsync(Ns, "events")).Select(e => e.Str("kind")));
    }

    [Fact]
    public async Task Motion_SeenByTheEventAndTheDelegates_IsRecordedOnce()
    {
        await using var host = Start();
        var motion = (FakeMotionManager)host.Services.GetRequiredService<IMotionActivityManager>();
        await motion.WaitForSubscriberAsync();

        await motion.Emit(new MotionActivityReading(MotionActivityType.Walking, MotionActivityConfidence.High, DateTimeOffset.UtcNow));

        var evt = Assert.Single(await host.ReadStreamAsync(Ns, "events"));
        Assert.Equal("motion", evt.Str("kind"));
        Assert.Equal("Walking", evt.Str("activity"));
        Assert.Equal("High", evt.Str("confidence"));
        Assert.Single(host.Services.GetRequiredService<AppMotionDelegate>().Readings);

        var status = await host.CallAsync(Ns, "status");
        Assert.Equal("walking", status.GetProperty("motion").GetProperty("lastReading").Str("activity"));
        Assert.Equal("walking", Assert.Single((await host.CallAsync(Ns, "readings")).GetProperty("motion").EnumerateArray()).Str("activity"));
    }

    [Fact]
    public async Task Clear_EmptiesThePluginBuffers()
    {
        await using var host = Start();
        await host.CallAsync(Ns, "simulate_reading", new { lat = 1, lng = 1 });
        await host.CallAsync(Ns, "simulate_geofence", new { region = "office" });

        await host.CallAsync(Ns, "clear");

        Assert.Empty(await host.ReadStreamAsync(Ns, "events"));
        Assert.Empty((await host.CallAsync(Ns, "readings")).GetProperty("gps").EnumerateArray());
        var office = (await host.CallAsync(Ns, "regions", new { requestState = false })).EnumerateArray().Single(r => r.Str("identifier") == "office");
        Assert.Null(office.Str("lastTransition"));
        Assert.Equal(3, host.Services.GetRequiredService<IGeofenceManager>().GetMonitorRegions().Count);
    }

    [Fact]
    public void Registering_Twice_AddsTheDelegatesOnce()
    {
        var services = new ServiceCollection().AddShinyLocationsDevFlow().AddShinyLocationsDevFlow();
        Assert.Single(services, d => d.ServiceType == typeof(IGpsDelegate));
        Assert.Single(services, d => d.ServiceType == typeof(IMotionActivityDelegate));
        Assert.Single(services, d => d.ServiceType == typeof(IGeofenceDelegate));
    }

    static GpsReading Reading(double lat, double lng)
        => new(new Position(lat, lng), 5, DateTimeOffset.UtcNow, 0, 0, 0, 0, 0);

    static PluginHost Start(bool gps = true, bool motion = true, bool geofencing = true, Action<IServiceCollection>? extra = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();

        // What AddGps<T>, AddMotionActivity<T> and AddGeofencing<T> register on a device, with fake managers.
        if (gps)
        {
            services.AddSingleton<IGpsManager, FakeGpsManager>();
            services.AddSingleton<AppGpsDelegate>();
            services.AddSingleton<IGpsDelegate>(sp => sp.GetRequiredService<AppGpsDelegate>());
        }
        if (motion)
        {
            services.AddSingleton<IMotionActivityManager, FakeMotionManager>();
            services.AddSingleton<AppMotionDelegate>();
            services.AddSingleton<IMotionActivityDelegate>(sp => sp.GetRequiredService<AppMotionDelegate>());
        }
        if (geofencing)
        {
            services.AddSingleton<IGeofenceManager>(sp =>
            {
                var manager = new FakeGeofenceManager(sp);
                manager.StartMonitoring(Office);
                manager.StartMonitoring(Home);
                manager.StartMonitoring(ExitOnly);
                return manager;
            });
            services.AddSingleton<AppGeofenceDelegate>();
            services.AddSingleton<IGeofenceDelegate>(sp => sp.GetRequiredService<AppGeofenceDelegate>());
        }
        extra?.Invoke(services);

        // What the app adds in a debug build. The agent finds the plugin in the services.
        services.AddShinyLocationsDevFlow();

        return PluginHost.Start(services.BuildServiceProvider());
    }
}
