namespace Shiny.Locations.MauiDevFlow;

// Extra delegates. Shiny resolves delegates with GetServices and calls every one, so the app's own still
// run. None of Shiny's GPS, motion or geofence managers behave differently when a delegate is added.

/// <summary>Records GPS readings Shiny delivers to delegates (iOS, Windows, and Android's realtime service).</summary>
sealed class DevFlowGpsDelegate(LocationsDevFlowRecorder recorder) : IGpsDelegate
{
    public Task OnReading(GpsReading reading)
    {
        recorder.Reading(reading, "delegate");
        return Task.CompletedTask;
    }
}

/// <summary>Records motion activity readings.</summary>
sealed class DevFlowMotionDelegate(LocationsDevFlowRecorder recorder) : IMotionActivityDelegate
{
    public Task OnReading(MotionActivityReading reading)
    {
        recorder.Motion(reading, "delegate");
        return Task.CompletedTask;
    }
}

/// <summary>Records geofence transitions.</summary>
sealed class DevFlowGeofenceDelegate(LocationsDevFlowRecorder recorder) : IGeofenceDelegate
{
    public Task OnStatusChanged(GeofenceState newStatus, GeofenceRegion region)
    {
        recorder.Geofence(newStatus, region, simulated: false);
        return Task.CompletedTask;
    }
}
