using System.Runtime.CompilerServices;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Locations.MauiDevFlow;

/// <summary>
/// Records GPS readings, motion activity and geofence transitions, real and simulated. A singleton from app
/// startup, so a background launch for a geofence or a location update is kept even before the DevFlow
/// agent starts.
/// </summary>
/// <remarks>Every method a capture hook calls catches its own exceptions, so recording never breaks the app.</remarks>
public sealed class LocationsDevFlowRecorder
{
    readonly object gate = new();
    readonly Queue<GpsReadingInfo> readings = new();
    readonly Queue<MotionReadingInfo> motions = new();
    readonly Dictionary<string, RegionTransition> transitions = new(StringComparer.OrdinalIgnoreCase);

    // Shiny raises its event and calls its delegates with the same reading object, so one reading seen
    // both ways is recorded once.
    readonly ConditionalWeakTable<object, object> seen = new();

    internal LocationsDevFlowRecorder(LocationsDevFlowOptions options)
    {
        Options = options;
        Events = new DevFlowEventStream<LocationEvent>(options.Capacity);
    }

    internal LocationsDevFlowOptions Options { get; }

    /// <summary>Readings, motion changes, geofence transitions and the plugin's actions, oldest first.</summary>
    public DevFlowEventStream<LocationEvent> Events { get; }

    internal GpsReadingInfo? LastReading
    {
        get { lock (gate) return readings.LastOrDefault(r => !r.Simulated); }
    }

    internal MotionReadingInfo? LastMotion
    {
        get { lock (gate) return motions.LastOrDefault(); }
    }

    internal int ReadingCount
    {
        get { lock (gate) return readings.Count; }
    }

    /// <summary>A real reading, from Shiny's event (<c>event</c>) or its delegates (<c>delegate</c>).</summary>
    internal void Reading(GpsReading reading, string source) => Safe(() =>
    {
        if (!seen.TryAdd(reading, source))
            return;
        Reading(reading, source, simulated: false, null, null);
    });

    internal void Reading(GpsReading reading, string source, bool simulated, IReadOnlyList<string>? delegates, string? error)
    {
        var info = new GpsReadingInfo(
            reading.Position.Latitude,
            reading.Position.Longitude,
            reading.PositionAccuracy,
            reading.Speed,
            reading.Heading,
            reading.Altitude,
            reading.Timestamp,
            reading.IsStationary,
            simulated,
            source);
        lock (gate)
            Add(readings, info);

        Events.Publish(new LocationEvent(
            "reading",
            simulated,
            source,
            info.Latitude,
            info.Longitude,
            info.Accuracy,
            info.Speed,
            info.Heading,
            Activity: null,
            Confidence: null,
            Region: null,
            State: null,
            delegates,
            error,
            Detail: null));
    }

    internal void Motion(MotionActivityReading reading, string source) => Safe(() =>
    {
        if (!seen.TryAdd(reading, source))
            return;

        var info = new MotionReadingInfo(reading.Activity, reading.Confidence, reading.Timestamp, source);
        lock (gate)
            Add(motions, info);

        Events.Publish(new LocationEvent(
            "motion",
            Simulated: false,
            source,
            null, null, null, null, null,
            reading.Activity.ToString(),
            reading.Confidence.ToString(),
            Region: null,
            State: null,
            Delegates: null,
            Error: null,
            Detail: null));
    });

    internal void Geofence(GeofenceState state, GeofenceRegion region, bool simulated, IReadOnlyList<string>? delegates = null, string? error = null) => Safe(() =>
    {
        lock (gate)
            transitions[region.Identifier] = new RegionTransition(state, simulated, DateTimeOffset.UtcNow);

        Events.Publish(new LocationEvent(
            "geofence",
            simulated,
            simulated ? "plugin" : "delegate",
            region.Center.Latitude,
            region.Center.Longitude,
            null, null, null,
            Activity: null,
            Confidence: null,
            region.Identifier,
            state.ToString(),
            delegates,
            error,
            Detail: null));
    });

    internal void Action(string kind, string? region, string detail) => Safe(() => Events.Publish(new LocationEvent(
        kind,
        Simulated: false,
        "plugin",
        null, null, null, null, null,
        Activity: null,
        Confidence: null,
        region,
        State: null,
        Delegates: null,
        Error: null,
        detail)));

    internal RegionTransition? LastTransition(string identifier)
    {
        lock (gate)
            return transitions.TryGetValue(identifier, out var transition) ? transition : null;
    }

    internal (IReadOnlyList<GpsReadingInfo> Gps, IReadOnlyList<MotionReadingInfo> Motion) GetReadings(int limit, bool? simulated)
    {
        lock (gate)
        {
            var take = Math.Max(1, limit);
            return (
                readings.Reverse().Where(r => simulated is null || r.Simulated == simulated).Take(take).ToList(),
                simulated == true ? [] : motions.Reverse().Take(take).ToList());
        }
    }

    internal void Clear()
    {
        lock (gate)
        {
            readings.Clear();
            motions.Clear();
            transitions.Clear();
        }
        Events.Clear();
    }

    void Add<T>(Queue<T> queue, T item)
    {
        queue.Enqueue(item);
        while (queue.Count > Math.Max(1, Options.ReadingCapacity))
            queue.Dequeue();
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
}

/// <summary>One entry in the <c>events</c> stream.</summary>
/// <param name="Kind">
/// <c>reading</c> (GPS), <c>motion</c>, <c>geofence</c> (a transition), or the plugin's actions
/// <c>listenerStopped</c> and <c>monitoringStopped</c>.
/// </param>
/// <param name="Simulated">True for readings and transitions the plugin's simulate tools delivered.</param>
/// <param name="Source">
/// Where it was seen: <c>event</c> (<c>IGpsManager.GpsReadingReceived</c> or the motion event),
/// <c>delegate</c> (Shiny called the delegates), or <c>plugin</c>.
/// </param>
/// <param name="Latitude">The reading's latitude, or the region's center.</param>
/// <param name="Longitude">The reading's longitude, or the region's center.</param>
/// <param name="Accuracy">Horizontal accuracy in meters.</param>
/// <param name="Speed">Speed in meters per second.</param>
/// <param name="Heading">Heading in degrees.</param>
/// <param name="Activity">The motion activity.</param>
/// <param name="Confidence">The motion activity confidence.</param>
/// <param name="Region">The geofence region identifier.</param>
/// <param name="State"><c>Entered</c>, <c>Exited</c> or <c>Dwelling</c> for geofence events.</param>
/// <param name="Delegates">For simulations, the app delegates that were called.</param>
/// <param name="Error">For simulations, the delegates that threw and why.</param>
/// <param name="Detail">A readable summary for the plugin's actions.</param>
public sealed record LocationEvent(
    string Kind,
    bool Simulated,
    string Source,
    double? Latitude,
    double? Longitude,
    double? Accuracy,
    double? Speed,
    double? Heading,
    string? Activity,
    string? Confidence,
    string? Region,
    string? State,
    IReadOnlyList<string>? Delegates,
    string? Error,
    string? Detail);

/// <summary>One GPS reading.</summary>
public sealed record GpsReadingInfo(
    double Latitude,
    double Longitude,
    double Accuracy,
    double Speed,
    double Heading,
    double Altitude,
    DateTimeOffset Timestamp,
    bool IsStationary,
    bool Simulated,
    string Source);

/// <summary>One motion activity reading.</summary>
public sealed record MotionReadingInfo(MotionActivityType Activity, MotionActivityConfidence Confidence, DateTimeOffset Timestamp, string Source);

/// <summary>The last transition the plugin saw for a region.</summary>
public sealed record RegionTransition(GeofenceState State, bool Simulated, DateTimeOffset At);
