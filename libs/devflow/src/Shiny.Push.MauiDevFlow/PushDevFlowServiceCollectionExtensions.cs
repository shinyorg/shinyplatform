using Microsoft.Extensions.DependencyInjection;
using Shiny.Push.MauiDevFlow;

namespace Shiny.Push;

/// <summary>Adds the Shiny.Push DevFlow plugin.</summary>
public static class PushDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Records every push, tap and token change through an extra <see cref="IPushDelegate"/>, and
    /// registers the DevFlow plugin that serves them and simulates pushes. Call it in debug builds only,
    /// before or after <c>AddPush</c>. The DevFlow agent picks the plugin up from the app's services.
    /// </summary>
    public static IServiceCollection AddShinyPushDevFlow(this IServiceCollection services, Action<PushDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(PushDevFlowRecorder)))
            return services;

        var options = new PushDevFlowOptions();
        configure?.Invoke(options);
        var recorder = new PushDevFlowRecorder(options);

        services.AddSingleton(recorder);
        services.AddSingleton<IPushDelegate>(new DevFlowPushDelegate(recorder));
        services.AddDevFlowExtension<PushDevFlowExtension>();
        return services;
    }
}
