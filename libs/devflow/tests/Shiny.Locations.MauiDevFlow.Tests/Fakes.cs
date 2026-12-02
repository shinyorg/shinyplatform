using Microsoft.Extensions.Logging.Abstractions;
using Shiny.Locations;

namespace Shiny.MauiDevFlow.Tests;

// The plain net10.0 Shiny.Gps and Shiny.Geofencing only have the browser GPS manager, and AddGps<T>,
// AddMotionActivity<T> and AddGeofencing<T> register nothing outside a browser. So the managers are fakes
// that deliver the way Shiny's platform managers do: raise the event, then RunDelegates with the same
// reading object (iOS GpsManager, both motion managers); geofences through RunDelegates only.

public class FakeGpsManager(IServiceProvider services) : IGpsManager
{
    EventHandler<GpsReading>? handlers;

    public GpsRequest? CurrentListener { get; set; }
    public AccessState Foreground { get; set; } = AccessState.Available;
    public AccessState Background { get; set; } = AccessState.Restricted;

    public event EventHandler<GpsReading> GpsReadingReceived
    {
        add => handlers += value;
        remove => handlers -= value;
    }

    public int Subscribers => handlers?.GetInvocationList().Length ?? 0;

    public AccessState GetCurrentStatus(GpsRequest request) => request.BackgroundMode == GpsBackgroundMode.None ? Foreground : Background;
    public Task<AccessState> RequestAccess(GpsRequest request) => Task.FromResult(GetCurrentStatus(request));
    public Task<GpsReading?> GetLastReading(TimeSpan? timeout = null) => throw new InvalidOperationException("would prompt for access");

    public Task StartListener(GpsRequest request)
    {
        CurrentListener = request;
        return Task.CompletedTask;
    }

    public Task StopListener()
    {
        CurrentListener = null;
        return Task.CompletedTask;
    }

    /// <summary>A reading as iOS delivers it: the event, then every delegate.</summary>
    public async Task Emit(GpsReading reading)
    {
        handlers?.Invoke(this, reading);
        await services.RunDelegates<IGpsDelegate>(d => d.OnReading(reading), NullLogger.Instance);
    }

    /// <summary>A reading on Android outside the realtime service: only the event.</summary>
    public void EmitEventOnly(GpsReading reading) => handlers?.Invoke(this, reading);

    public async Task WaitForSubscriberAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (Subscribers == 0)
        {
            if (DateTime.UtcNow > deadline)
                throw new Xunit.Sdk.XunitException("The plugin never subscribed to GpsReadingReceived.");
            await Task.Delay(10);
        }
    }
}

public class FakeMotionManager(IServiceProvider services) : IMotionActivityManager
{
    EventHandler<MotionActivityReading>? handlers;

    public bool IsListening { get; set; } = true;
    public int Subscribers => handlers?.GetInvocationList().Length ?? 0;

    public event EventHandler<MotionActivityReading> MotionActivityReadingReceived
    {
        add => handlers += value;
        remove => handlers -= value;
    }

    public AccessState GetCurrentStatus() => AccessState.Available;
    public Task<AccessState> RequestAccess() => Task.FromResult(AccessState.Available);
    public Task<MotionActivityReading?> GetLastReading() => throw new InvalidOperationException("would prompt for access");
    public Task StartListener()
    {
        IsListening = true;
        return Task.CompletedTask;
    }

    public Task StopListener()
    {
        IsListening = false;
        return Task.CompletedTask;
    }

    public async Task Emit(MotionActivityReading reading)
    {
        handlers?.Invoke(this, reading);
        await services.RunDelegates<IMotionActivityDelegate>(d => d.OnReading(reading), NullLogger.Instance);
    }

    public async Task WaitForSubscriberAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (Subscribers == 0)
        {
            if (DateTime.UtcNow > deadline)
                throw new Xunit.Sdk.XunitException("The plugin never subscribed to MotionActivityReadingReceived.");
            await Task.Delay(10);
        }
    }
}

public class FakeGeofenceManager(IServiceProvider services) : IGeofenceManager
{
    readonly List<GeofenceRegion> regions = [];

    public Dictionary<string, GeofenceState> States { get; } = [];

    /// <summary>Regions whose state the platform never answers for.</summary>
    public HashSet<string> Unanswered { get; } = [];

    public AccessState CurrentStatus => AccessState.Available;
    public Task<AccessState> RequestAccess() => Task.FromResult(AccessState.Available);
    public IList<GeofenceRegion> GetMonitorRegions() => regions.ToList();

    public Task StartMonitoring(GeofenceRegion region)
    {
        regions.Add(region);
        return Task.CompletedTask;
    }

    public Task StopMonitoring(string identifier)
    {
        regions.RemoveAll(r => r.Identifier == identifier);
        return Task.CompletedTask;
    }

    public Task StopAllMonitoring()
    {
        regions.Clear();
        return Task.CompletedTask;
    }

    public async Task<GeofenceState> RequestState(GeofenceRegion region, CancellationToken cancelToken = default)
    {
        if (Unanswered.Contains(region.Identifier))
            await Task.Delay(Timeout.Infinite, cancelToken);
        return States.TryGetValue(region.Identifier, out var state) ? state : GeofenceState.Unknown;
    }

    /// <summary>What the platform manager does when the OS reports a crossing.</summary>
    public Task Fire(GeofenceState state, string identifier)
        => services.RunDelegates<IGeofenceDelegate>(d => d.OnStatusChanged(state, regions.Single(r => r.Identifier == identifier)), NullLogger.Instance);
}

public class AppGpsDelegate : IGpsDelegate
{
    public List<GpsReading> Readings { get; } = [];

    public Task OnReading(GpsReading reading)
    {
        lock (Readings)
            Readings.Add(reading);
        return Task.CompletedTask;
    }
}

public class FailingGpsDelegate : IGpsDelegate
{
    public Task OnReading(GpsReading reading) => throw new InvalidOperationException("bad fix");
}

public class AppMotionDelegate : IMotionActivityDelegate
{
    public List<MotionActivityReading> Readings { get; } = [];

    public Task OnReading(MotionActivityReading reading)
    {
        lock (Readings)
            Readings.Add(reading);
        return Task.CompletedTask;
    }
}

public class AppGeofenceDelegate : IGeofenceDelegate
{
    public List<(GeofenceState State, string Region)> Transitions { get; } = [];

    public Task OnStatusChanged(GeofenceState newStatus, GeofenceRegion region)
    {
        lock (Transitions)
            Transitions.Add((newStatus, region.Identifier));
        return Task.CompletedTask;
    }
}
