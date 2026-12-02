using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Locations.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny GPS, motion activity and geofencing. Registered by
/// <see cref="LocationsDevFlowServiceCollectionExtensions.AddShinyLocationsDevFlow"/>.
/// </summary>
public sealed class LocationsDevFlowExtension(LocationsDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny GPS, motion activity and geofencing: permission, the GPS listener, recent readings, monitored regions with their state, and simulated GPS readings and geofence crossings delivered straight to the app's own Shiny delegates, so location handling can be tested on a simulator.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.locations";

    const string Category = "location";
    static readonly TimeSpan MaxStateTimeout = TimeSpan.FromSeconds(30);

    EventHandler<GpsReading>? onReading;
    EventHandler<MotionActivityReading>? onMotion;
    IGpsManager? observedGps;
    IMotionActivityManager? observedMotion;

    /// <summary>Tools are published to MCP as <c>ext_locations_*</c>.</summary>
    public override string? ToolPrefix => "locations";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Which of GPS, motion activity and geofencing the app registered, with permission for each (read, never requested), the running GPS listener (background mode, precise accuracy, auto-restart) or null, the last real GPS reading and motion activity seen, the monitored region count, and the app's delegates that the simulate tools call. Start here.",
            "GET",
            "/status",
            Tool.Sync(_ => GetStatus()),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "regions",
            "The geofence regions the app monitors: identifier, center, radius, single use, notify on entry and exit, dwell time, the last transition the plugin saw (real or simulated), and the current state asked of the platform with IGeofenceManager.RequestState (Entered, Exited or Unknown) unless requestState=false. Use the identifier with simulate_geofence and stop_monitoring.",
            "GET",
            "/regions",
            GetRegionsAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "requestState": { "type": "boolean", "description": "Ask the platform for each region's current state. Defaults to true. On a device this can take a GPS fix." },
                    "timeoutSeconds": { "type": "integer", "description": "How long to wait for each region's state. Defaults to 5, at most 30." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "readings",
            "Recent GPS readings (latitude, longitude, accuracy in meters, speed in m/s, heading, altitude, time, simulated or real and whether Shiny's event or its delegates delivered it) and motion activity readings, newest first. Real readings arrive only while the app's GPS listener runs (see status).",
            "GET",
            "/readings",
            Tool.Sync(request =>
            {
                bool? simulated = request.GetString("source") switch
                {
                    "real" => false,
                    "simulated" => true,
                    _ => null
                };
                var (gps, motion) = recorder.GetReadings(request.GetInt("limit", 20), simulated);
                return new LocationReadings(gps, motion);
            }),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "limit": { "type": "integer", "description": "How many of each to return. Defaults to 20." },
                    "source": { "type": "string", "enum": ["all", "real", "simulated"], "description": "Only real or only simulated GPS readings. Defaults to all." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "stop_listener",
            "Stops the app's GPS listener through IGpsManager.StopListener, and with motion=true the motion activity listener too. This is real: background tracking ends until the app starts the listener again. Returns the listener that was running.",
            "POST",
            "/stop-listener",
            StopListenerAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "motion": { "type": "boolean", "description": "Also stop the motion activity listener." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "simulate_reading",
            "Delivers a GPS reading built from lat, lng, accuracy (meters, default 5), speed (m/s, default 0), heading (degrees, default 0) and altitude (meters, default 0) to the app's own IGpsDelegates, as Shiny does for a background reading. Works on a simulator with no location set. IGpsManager.GpsReadingReceived is NOT raised and the manager's last reading is not changed, so code that listens to the event or awaits GetCurrentPosition() sees nothing; for that, move the OS location instead (maui apple simulator location set on an iOS simulator, adb emu geo fix on an Android emulator). Delegates derived from GpsDelegate still apply their distance and time filters. Returns each delegate called and any exception it threw.",
            "POST",
            "/simulate-reading",
            SimulateReadingAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "lat": { "type": "number", "description": "Latitude, -90 to 90." },
                    "lng": { "type": "number", "description": "Longitude, -180 to 180." },
                    "accuracy": { "type": "number", "description": "Horizontal accuracy in meters. Defaults to 5." },
                    "speed": { "type": "number", "description": "Speed in meters per second. Defaults to 0." },
                    "heading": { "type": "number", "description": "Heading in degrees. Defaults to 0." },
                    "altitude": { "type": "number", "description": "Altitude in meters. Defaults to 0." }
                  },
                  "required": ["lat", "lng"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "simulate_geofence",
            "Calls the app's own IGeofenceDelegates with a transition (entered, exited or dwelling) for a monitored region, as Shiny does when the OS reports a crossing. The region must be one the app monitors (see regions). Shiny's own handling is bypassed: a single-use region is not removed, no dwell timer starts on entry, and the region's notifyOnEntry/notifyOnExit and dwell time are checked unless force=true. Returns each delegate called and any exception it threw.",
            "POST",
            "/simulate-geofence",
            SimulateGeofenceAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "region": { "type": "string", "description": "The region identifier." },
                    "state": { "type": "string", "enum": ["entered", "exited", "dwelling"], "description": "The transition. Defaults to entered." },
                    "force": { "type": "boolean", "description": "Deliver it even when the region would not report it (notifyOnEntry/notifyOnExit false, or dwelling without a dwell time)." }
                  },
                  "required": ["region"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "stop_monitoring",
            "Stops monitoring one region through IGeofenceManager.StopMonitoring, or every region with all=true (StopAllMonitoring). This is real: the app stops receiving transitions for them until it monitors them again. Returns the regions still monitored.",
            "POST",
            "/stop-monitoring",
            StopMonitoringAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "region": { "type": "string", "description": "The region identifier." },
                    "all": { "type": "boolean", "description": "Stop monitoring every region." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's readings, last region transitions and event feed. Location services are not affected.",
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
            "GPS readings, motion activity changes and geofence transitions as Shiny delivers them, plus the plugin's simulations (simulated=true) and actions.",
            recorder.Events,
            ["kind", "simulated", "latitude", "longitude", "activity", "region", "state", "error"]);
    }

    /// <inheritdoc />
    protected override Task StartAsync(IDevFlowExtensionContext context, CancellationToken cancellationToken)
    {
        // On Android, IGpsDelegate only runs while the realtime foreground service does; the event is
        // raised for every reading on every platform. Readings seen both ways are recorded once.
        if (services.GetService<IGpsManager>() is { } gps)
        {
            onReading = (_, reading) => recorder.Reading(reading, "event");
            gps.GpsReadingReceived += onReading;
            observedGps = gps;
        }
        if (services.GetService<IMotionActivityManager>() is { } motion)
        {
            onMotion = (_, reading) => recorder.Motion(reading, "event");
            motion.MotionActivityReadingReceived += onMotion;
            observedMotion = motion;
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override Task StopAsync(CancellationToken cancellationToken)
    {
        if (observedGps is not null && onReading is not null)
            observedGps.GpsReadingReceived -= onReading;
        if (observedMotion is not null && onMotion is not null)
            observedMotion.MotionActivityReadingReceived -= onMotion;
        observedGps = null;
        observedMotion = null;
        return Task.CompletedTask;
    }

    internal LocationsStatus GetStatus()
    {
        var errors = new List<string>();
        var gps = services.GetService<IGpsManager>();
        var motion = services.GetService<IMotionActivityManager>();
        var geofences = services.GetService<IGeofenceManager>();

        GpsStatus? gpsStatus = null;
        if (gps is not null)
        {
            GpsRequest? listener = Try(() => gps.CurrentListener, "gps listener", errors);
            gpsStatus = new GpsStatus(
                Describe.TypeName(gps.GetType()),
                Try(() => (AccessState?)gps.GetCurrentStatus(GpsRequest.Foreground), "gps foreground access", errors),
                Try(() => (AccessState?)gps.GetCurrentStatus(GpsRequest.Background), "gps background access", errors),
                listener is null ? null : new ListenerInfo(listener.BackgroundMode, listener.RequestPreciseAccuracy, listener.AutoRestart),
                recorder.LastReading,
                AppDelegates<IGpsDelegate, DevFlowGpsDelegate>());
        }

        MotionStatus? motionStatus = null;
        if (motion is not null)
        {
            motionStatus = new MotionStatus(
                Describe.TypeName(motion.GetType()),
                Try(() => (AccessState?)motion.GetCurrentStatus(), "motion access", errors),
                Try(() => (bool?)motion.IsListening, "motion listening", errors),
                recorder.LastMotion,
                AppDelegates<IMotionActivityDelegate, DevFlowMotionDelegate>());
        }

        GeofenceStatus? geofenceStatus = null;
        if (geofences is not null)
        {
            geofenceStatus = new GeofenceStatus(
                Describe.TypeName(geofences.GetType()),
                Try(() => (AccessState?)geofences.CurrentStatus, "geofence access", errors),
                Try(() => (int?)geofences.GetMonitorRegions().Count, "regions", errors),
                AppDelegates<IGeofenceDelegate, DevFlowGeofenceDelegate>());
        }

        return new LocationsStatus(gpsStatus, motionStatus, geofenceStatus, recorder.Events.LastSequence, errors);
    }

    async Task<DevFlowResponse> GetRegionsAsync(DevFlowRequest request)
    {
        if (services.GetService<IGeofenceManager>() is not { } manager)
            return DevFlowResponse.Error("Shiny geofencing is not registered in the app. Call services.AddGeofencing<TDelegate>().", 409);

        IList<GeofenceRegion> regions;
        try
        {
            regions = manager.GetMonitorRegions();
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"Could not list regions: {Describe.Error(ex)}", 500);
        }

        var requestState = request.GetBool("requestState", defaultValue: true);
        var timeout = TimeSpan.FromSeconds(Math.Clamp(request.GetInt("timeoutSeconds", 5), 1, (int)MaxStateTimeout.TotalSeconds));
        var infos = await Task.WhenAll(regions.Select(async region =>
        {
            GeofenceState? state = null;
            string? stateError = null;
            if (requestState)
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(request.CancellationToken);
                cts.CancelAfter(timeout);
                try
                {
                    state = await manager.RequestState(region, cts.Token).WaitAsync(cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!request.CancellationToken.IsCancellationRequested)
                {
                    stateError = $"No answer within {timeout.TotalSeconds:0} seconds.";
                }
                catch (Exception ex)
                {
                    stateError = Describe.Error(ex);
                }
            }
            return new RegionInfo(
                region.Identifier,
                region.Center.Latitude,
                region.Center.Longitude,
                Math.Round(region.Radius.TotalMeters, 2),
                region.SingleUse,
                region.NotifyOnEntry,
                region.NotifyOnExit,
                region.DwellTime,
                state,
                stateError,
                recorder.LastTransition(region.Identifier));
        })).ConfigureAwait(false);

        return DevFlowResponse.Json(infos);
    }

    async Task<DevFlowResponse> StopListenerAsync(DevFlowRequest request)
    {
        var gps = services.GetService<IGpsManager>();
        var stopMotion = request.GetBool("motion");
        var motion = stopMotion ? services.GetService<IMotionActivityManager>() : null;
        if (gps is null && motion is null)
            return DevFlowResponse.Error("Shiny GPS is not registered in the app. Call services.AddGps().", 409);

        GpsRequest? previous = null;
        bool? motionWasListening = null;
        try
        {
            if (gps is not null)
            {
                previous = gps.CurrentListener;
                await gps.StopListener().ConfigureAwait(false);
            }
            if (motion is not null)
            {
                motionWasListening = motion.IsListening;
                await motion.StopListener().ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"Stopping the listener failed: {Describe.Error(ex)}", 500);
        }

        var result = new StopListenerResult(
            previous is null ? null : new ListenerInfo(previous.BackgroundMode, previous.RequestPreciseAccuracy, previous.AutoRestart),
            gps?.CurrentListener is { } now ? new ListenerInfo(now.BackgroundMode, now.RequestPreciseAccuracy, now.AutoRestart) : null,
            motionWasListening,
            motion?.IsListening);
        recorder.Action(
            "listenerStopped",
            null,
            $"gps: {(previous is null ? "was not running" : previous.BackgroundMode.ToString())}" + (motion is null ? "" : $", motion: {(motionWasListening == true ? "stopped" : "was not running")}"));
        return DevFlowResponse.Json(result);
    }

    async Task<DevFlowResponse> SimulateReadingAsync(DevFlowRequest request)
    {
        var lat = GetDouble(request, "lat");
        var lng = GetDouble(request, "lng");
        if (lat is not { } latitude || lng is not { } longitude)
            return DevFlowResponse.Error("lat and lng are required numbers.");
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
            return DevFlowResponse.Error("lat must be -90 to 90 and lng -180 to 180.");

        var delegates = AppDelegateInstances<IGpsDelegate, DevFlowGpsDelegate>();
        if (delegates.Count == 0)
            return DevFlowResponse.Error("The app has no IGpsDelegate to deliver to. Register one with services.AddGps<TDelegate>().", 409);

        var reading = new GpsReading(
            new Position(latitude, longitude),
            GetDouble(request, "accuracy") ?? 5,
            DateTimeOffset.UtcNow,
            GetDouble(request, "heading") ?? 0,
            HeadingAccuracy: 0,
            GetDouble(request, "altitude") ?? 0,
            GetDouble(request, "speed") ?? 0,
            SpeedAccuracy: 0);

        var calls = await CallAsync(delegates, nameof(IGpsDelegate.OnReading), d => d.OnReading(reading)).ConfigureAwait(false);
        recorder.Reading(reading, "plugin", simulated: true, calls.Select(c => c.Delegate).ToList(), Errors(calls));
        return DevFlowResponse.Json(new SimulationResult(calls.Count(c => c.Error is not null), calls));
    }

    async Task<DevFlowResponse> SimulateGeofenceAsync(DevFlowRequest request)
    {
        if (services.GetService<IGeofenceManager>() is not { } manager)
            return DevFlowResponse.Error("Shiny geofencing is not registered in the app. Call services.AddGeofencing<TDelegate>().", 409);
        if (request.GetString("region") is not { } identifier)
            return DevFlowResponse.Error("region is required: a monitored region identifier (see the regions tool).");

        GeofenceState state;
        switch (request.GetString("state")?.ToLowerInvariant() ?? "entered")
        {
            case "entered" or "enter":
                state = GeofenceState.Entered;
                break;
            case "exited" or "exit":
                state = GeofenceState.Exited;
                break;
            case "dwelling" or "dwell":
                state = GeofenceState.Dwelling;
                break;
            default:
                return DevFlowResponse.Error("state must be entered, exited or dwelling.");
        }

        IList<GeofenceRegion> regions;
        try
        {
            regions = manager.GetMonitorRegions();
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"Could not list regions: {Describe.Error(ex)}", 500);
        }

        var region = regions.FirstOrDefault(r => r.Identifier.Equals(identifier, StringComparison.InvariantCultureIgnoreCase));
        if (region is null)
        {
            var known = regions.Count == 0 ? "none" : string.Join(", ", regions.Select(r => r.Identifier));
            return DevFlowResponse.Error($"'{identifier}' is not a monitored region. Monitored: {known}.", 404);
        }

        if (!request.GetBool("force"))
        {
            var reason = state switch
            {
                GeofenceState.Entered when !region.NotifyOnEntry => "notifyOnEntry is false",
                GeofenceState.Exited when !region.NotifyOnExit => "notifyOnExit is false",
                GeofenceState.Dwelling when region.DwellTime is null => "it has no dwell time",
                _ => null
            };
            if (reason is not null)
                return DevFlowResponse.Error($"Shiny would not report {state} for '{region.Identifier}': {reason}. Pass force=true to deliver it anyway.", 409);
        }

        var delegates = AppDelegateInstances<IGeofenceDelegate, DevFlowGeofenceDelegate>();
        if (delegates.Count == 0)
            return DevFlowResponse.Error("The app has no IGeofenceDelegate to deliver to. Register one with services.AddGeofencing<TDelegate>().", 409);

        var calls = await CallAsync(delegates, nameof(IGeofenceDelegate.OnStatusChanged), d => d.OnStatusChanged(state, region)).ConfigureAwait(false);
        recorder.Geofence(state, region, simulated: true, calls.Select(c => c.Delegate).ToList(), Errors(calls));
        return DevFlowResponse.Json(new GeofenceSimulationResult(region.Identifier, state, calls.Count(c => c.Error is not null), calls));
    }

    async Task<DevFlowResponse> StopMonitoringAsync(DevFlowRequest request)
    {
        if (services.GetService<IGeofenceManager>() is not { } manager)
            return DevFlowResponse.Error("Shiny geofencing is not registered in the app. Call services.AddGeofencing<TDelegate>().", 409);

        var all = request.GetBool("all");
        var identifier = request.GetString("region");
        if (!all && identifier is null)
            return DevFlowResponse.Error("Pass region, or all=true.");

        try
        {
            if (all)
            {
                await manager.StopAllMonitoring().ConfigureAwait(false);
            }
            else
            {
                var region = manager.GetMonitorRegions().FirstOrDefault(r => r.Identifier.Equals(identifier, StringComparison.InvariantCultureIgnoreCase));
                if (region is null)
                    return DevFlowResponse.Error($"'{identifier}' is not a monitored region.", 404);
                identifier = region.Identifier;
                await manager.StopMonitoring(identifier).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"Stopping monitoring failed: {Describe.Error(ex)}", 500);
        }

        recorder.Action("monitoringStopped", all ? null : identifier, all ? "all regions" : "one region");
        var remaining = manager.GetMonitorRegions().Select(r => r.Identifier).ToList();
        return DevFlowResponse.Json(new StopMonitoringResult(all ? null : identifier, remaining));
    }

    List<string> AppDelegates<TDelegate, TPlugin>() where TDelegate : class
        => AppDelegateInstances<TDelegate, TPlugin>().Select(d => Describe.TypeName(d.GetType())).ToList();

    /// <summary>The app's own delegates, resolved the way Shiny resolves them, without the plugin's.</summary>
    List<TDelegate> AppDelegateInstances<TDelegate, TPlugin>() where TDelegate : class
        => services.GetServices<TDelegate>().Where(d => d is not TPlugin).ToList();

    /// <summary>
    /// Calls every delegate concurrently and waits for all of them, as Shiny's RunDelegates does, but
    /// reports each delegate's exception instead of only logging it.
    /// </summary>
    static async Task<IReadOnlyList<DelegateCall>> CallAsync<T>(IEnumerable<T> delegates, string method, Func<T, Task> call) where T : class
    {
        var calls = delegates.Select(async d =>
        {
            var name = Describe.TypeName(d.GetType());
            try
            {
                await call(d).ConfigureAwait(false);
                return new DelegateCall(name, method, null);
            }
            catch (Exception ex)
            {
                return new DelegateCall(name, method, Describe.Error(ex));
            }
        });
        return await Task.WhenAll(calls).ConfigureAwait(false);
    }

    static string? Errors(IReadOnlyList<DelegateCall> calls)
        => calls.Where(c => c.Error is not null).Select(c => $"{c.Delegate}: {c.Error}").ToList() is { Count: > 0 } errors
            ? string.Join("; ", errors)
            : null;

    static double? GetDouble(DevFlowRequest request, string name)
        => double.TryParse(request.GetParameter(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? value
            : null;

    static T? Try<T>(Func<T?> read, string what, List<string> errors)
    {
        try
        {
            return read();
        }
        catch (Exception ex)
        {
            errors.Add($"{what}: {Describe.Error(ex)}");
            return default;
        }
    }
}

/// <summary>Result of the <c>status</c> tool. A section is null when the app did not register that service.</summary>
public sealed record LocationsStatus(GpsStatus? Gps, MotionStatus? Motion, GeofenceStatus? Geofencing, long EventsPublished, IReadOnlyList<string> Errors);

/// <summary>GPS in the <c>status</c> tool.</summary>
/// <param name="Manager">The GPS manager's type.</param>
/// <param name="ForegroundAccess">Permission for foreground location, read without asking.</param>
/// <param name="BackgroundAccess">Permission for background location, read without asking.</param>
/// <param name="Listener">The running listener, or null.</param>
/// <param name="LastReading">The last real reading the plugin saw.</param>
/// <param name="AppDelegates">The app's <see cref="IGpsDelegate"/>s, which <c>simulate_reading</c> calls.</param>
public sealed record GpsStatus(string Manager, AccessState? ForegroundAccess, AccessState? BackgroundAccess, ListenerInfo? Listener, GpsReadingInfo? LastReading, IReadOnlyList<string> AppDelegates);

/// <summary>A GPS listener's request.</summary>
public sealed record ListenerInfo(GpsBackgroundMode BackgroundMode, bool RequestPreciseAccuracy, bool AutoRestart);

/// <summary>Motion activity in the <c>status</c> tool.</summary>
public sealed record MotionStatus(string Manager, AccessState? Access, bool? IsListening, MotionReadingInfo? LastReading, IReadOnlyList<string> AppDelegates);

/// <summary>Geofencing in the <c>status</c> tool.</summary>
/// <param name="Manager">The geofence manager's type.</param>
/// <param name="Access">Permission, read without asking.</param>
/// <param name="MonitoredRegions">How many regions are monitored.</param>
/// <param name="AppDelegates">The app's <see cref="IGeofenceDelegate"/>s, which <c>simulate_geofence</c> calls.</param>
public sealed record GeofenceStatus(string Manager, AccessState? Access, int? MonitoredRegions, IReadOnlyList<string> AppDelegates);

/// <summary>One region in the <c>regions</c> tool.</summary>
/// <param name="Identifier">The region identifier.</param>
/// <param name="Latitude">The center's latitude.</param>
/// <param name="Longitude">The center's longitude.</param>
/// <param name="RadiusMeters">The radius.</param>
/// <param name="SingleUse">Shiny stops monitoring it after its first transition.</param>
/// <param name="NotifyOnEntry">Entering is reported.</param>
/// <param name="NotifyOnExit">Exiting is reported.</param>
/// <param name="DwellTime">How long the device must stay inside for <c>Dwelling</c>.</param>
/// <param name="State">The state the platform reports now, when asked.</param>
/// <param name="StateError">Why the state could not be read.</param>
/// <param name="LastTransition">The last transition the plugin saw, real or simulated.</param>
public sealed record RegionInfo(
    string Identifier,
    double Latitude,
    double Longitude,
    double RadiusMeters,
    bool SingleUse,
    bool NotifyOnEntry,
    bool NotifyOnExit,
    TimeSpan? DwellTime,
    GeofenceState? State,
    string? StateError,
    RegionTransition? LastTransition);

/// <summary>Result of the <c>readings</c> tool.</summary>
public sealed record LocationReadings(IReadOnlyList<GpsReadingInfo> Gps, IReadOnlyList<MotionReadingInfo> Motion);

/// <summary>Result of the <c>stop_listener</c> tool.</summary>
public sealed record StopListenerResult(ListenerInfo? Previous, ListenerInfo? Current, bool? MotionWasListening, bool? MotionListening);

/// <summary>Result of the <c>simulate_reading</c> tool.</summary>
/// <param name="Failed">How many delegate calls threw.</param>
/// <param name="Calls">Each delegate called.</param>
public sealed record SimulationResult(int Failed, IReadOnlyList<DelegateCall> Calls);

/// <summary>Result of the <c>simulate_geofence</c> tool.</summary>
public sealed record GeofenceSimulationResult(string Region, GeofenceState State, int Failed, IReadOnlyList<DelegateCall> Calls);

/// <summary>Result of the <c>stop_monitoring</c> tool.</summary>
public sealed record StopMonitoringResult(string? Stopped, IReadOnlyList<string> Remaining);

/// <summary>One app delegate called by a simulation.</summary>
/// <param name="Delegate">The delegate type.</param>
/// <param name="Method">The method called.</param>
/// <param name="Error">The exception it threw, if any.</param>
public sealed record DelegateCall(string Delegate, string Method, string? Error);
