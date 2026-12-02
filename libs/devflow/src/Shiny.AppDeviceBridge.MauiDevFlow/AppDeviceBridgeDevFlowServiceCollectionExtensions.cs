using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Shiny.AppDeviceBridge.MauiDevFlow;
using Shiny.Net.HttpServer;

namespace Shiny.AppDeviceBridge;

/// <summary>Adds the Shiny.AppDeviceBridge DevFlow plugin.</summary>
public static class AppDeviceBridgeDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Records every call the web app makes to the bridges and the WebView host's status changes, and registers the
    /// DevFlow plugin that serves them. Call it in debug builds only, before or after <c>UseAppDeviceBridge</c>. The
    /// DevFlow agent picks the plugin up from the app's services.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Traffic comes from the bridge server's own <see cref="TrafficRecorder"/>, which this registers if the app has not
    /// (the app's <c>UseTrafficMonitor</c> or <c>AddTrafficRecorder</c> registers the same one). It sits ahead of the
    /// bridge server's caller checks, so calls the bridge policy refuses are recorded too, and it keeps the last few hundred
    /// requests in memory from the moment the server starts.
    /// </para>
    /// <para>
    /// This does not register the bridge server itself, so the order relative to <c>UseAppDeviceBridge</c> does not
    /// matter. It does register Shiny.Net.HttpServer's configuration if the app has not yet, as every plugin on that
    /// server does.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddShinyAppDeviceBridgeDevFlow(this IServiceCollection services, Action<AppDeviceBridgeDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(AppDeviceBridgeDevFlowRecorder)))
            return services;

        var options = new AppDeviceBridgeDevFlowOptions();
        configure?.Invoke(options);

        var recorder = new AppDeviceBridgeDevFlowRecorder(options);
        services.AddSingleton(recorder);

        // What http.AddTrafficRecorder registers, without the AddAppDeviceBridge call it makes first: a bridge server
        // registered here would make a MAUI app's UseAppDeviceBridge believe it had already run, and skip the host setup
        // and the server start it does on its first call. The bridge server adds the recorder's middleware when it
        // composes, whichever registration came first.
        if (services.FirstOrDefault(d => d.ServiceType == typeof(TrafficRecorderOptions))?.ImplementationInstance is not TrafficRecorderOptions trafficOptions)
        {
            trafficOptions = new TrafficRecorderOptions();
            services.AddSingleton(trafficOptions);
        }
        options.ConfigureTraffic?.Invoke(trafficOptions);
        services.TryAddSingleton(sp => new TrafficRecorder(
            sp.GetRequiredService<TrafficRecorderOptions>(),
            sp.GetService<TimeProvider>(),
            sp.GetService<ILoggerFactory>()));

        // Runs when the app's server is first created, before it serves anything.
        new ShinyHttpServerBuilder(services).Configure(recorder.Attach);

        services.AddDevFlowExtension<AppDeviceBridgeDevFlowExtension>();
        return services;
    }
}
