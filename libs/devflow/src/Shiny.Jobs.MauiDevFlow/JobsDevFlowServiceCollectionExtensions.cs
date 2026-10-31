using Microsoft.Extensions.DependencyInjection;
using Shiny.Jobs.MauiDevFlow;

namespace Shiny.Jobs;

/// <summary>Adds the Shiny.Jobs DevFlow plugin.</summary>
public static class JobsDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Registers the DevFlow plugin that lists the app's jobs and runs them on demand. Call it in debug
    /// builds only, before or after <c>AddJob</c>. The DevFlow agent picks the plugin up from the app's
    /// services.
    /// </summary>
    public static IServiceCollection AddShinyJobsDevFlow(this IServiceCollection services, Action<JobsDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(JobsDevFlowRecorder)))
            return services;

        var options = new JobsDevFlowOptions();
        configure?.Invoke(options);

        services.AddSingleton(new JobsDevFlowRecorder(options));
        services.AddDevFlowExtension<JobsDevFlowExtension>();
        return services;
    }
}
