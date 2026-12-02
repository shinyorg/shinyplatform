using Microsoft.Extensions.DependencyInjection;
using Shiny.Locations.MauiDevFlow;

namespace Shiny.Locations;

/// <summary>Adds the Shiny GPS, motion activity and geofencing DevFlow plugin.</summary>
public static class LocationsDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Records GPS readings, motion activity and geofence transitions through extra Shiny delegates and the
    /// GPS manager's reading event, and registers the DevFlow plugin that serves them and simulates readings
    /// and crossings. Works with any of <c>AddGps</c>, <c>AddMotionActivity</c> and <c>AddGeofencing</c>, in
    /// any order. Call it in debug builds only. The DevFlow agent picks the plugin up from the app's services.
    /// </summary>
    public static IServiceCollection AddShinyLocationsDevFlow(this IServiceCollection services, Action<LocationsDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(LocationsDevFlowRecorder)))
            return services;

        var options = new LocationsDevFlowOptions();
        configure?.Invoke(options);
        var recorder = new LocationsDevFlowRecorder(options);

        services.AddSingleton(recorder);
        services.AddSingleton<IGpsDelegate>(new DevFlowGpsDelegate(recorder));
        services.AddSingleton<IMotionActivityDelegate>(new DevFlowMotionDelegate(recorder));
        services.AddSingleton<IGeofenceDelegate>(new DevFlowGeofenceDelegate(recorder));
        services.AddDevFlowExtension<LocationsDevFlowExtension>();
        return services;
    }
}
