using Microsoft.Extensions.DependencyInjection;
using Shiny.Health.MauiDevFlow;

namespace Shiny.Health;

/// <summary>Adds the Shiny.Health DevFlow plugin.</summary>
public static class HealthDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Wraps the app's <see cref="IHealthService"/> so the reads, writes, permission requests and observations
    /// the app makes are recorded, and registers the DevFlow plugin that serves them along with read, write and
    /// observe tools. Call it in debug builds only. The DevFlow agent picks the plugin up from the app's
    /// services.
    /// </summary>
    /// <remarks>
    /// <b>Call it after</b> <c>AddHealthIntegration</c>. That registers the health service with
    /// <c>AddSingleton</c>, so a registration made after this call replaces the wrapper and the app's own calls
    /// are not recorded (the tools still work, and <c>status</c> says so). On plain <c>net10.0</c>
    /// <c>AddHealthIntegration</c> registers nothing; register your own <see cref="IHealthService"/> first.
    /// </remarks>
    public static IServiceCollection AddShinyHealthDevFlow(this IServiceCollection services, Action<HealthDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(HealthDevFlowRecorder)))
            return services;

        var options = new HealthDevFlowOptions();
        configure?.Invoke(options);
        var recorder = new HealthDevFlowRecorder(options);
        services.AddSingleton(recorder);

        if (options.CaptureAppCalls)
            Wrap(services, recorder);

        services.AddDevFlowExtension<HealthDevFlowExtension>();
        return services;
    }

    /// <summary>Replaces the health service registration in effect with a singleton wrapper around it.</summary>
    static void Wrap(IServiceCollection services, HealthDevFlowRecorder recorder)
    {
        var registration = services.LastOrDefault(d => d.ServiceType == typeof(IHealthService) && !d.IsKeyedService);
        if (registration is null)
            return;

        services.Remove(registration);
        services.AddSingleton(sp =>
        {
            var inner = registration.ImplementationInstance as IHealthService
                ?? (IHealthService?)registration.ImplementationFactory?.Invoke(sp)
                ?? (IHealthService)ActivatorUtilities.CreateInstance(sp, registration.ImplementationType!);
            return DevFlowHealthService.TryWrap(inner, recorder);
        });
    }
}
