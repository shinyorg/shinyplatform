using Microsoft.Extensions.DependencyInjection;
using Shiny.Mediator.MauiDevFlow;

namespace Shiny.Mediator;

/// <summary>Adds the Shiny.Mediator DevFlow plugin.</summary>
public static class MediatorDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Records every request, command, event and stream that goes through the mediator, and registers
    /// the DevFlow plugin that serves them. Call it in debug builds only, before or after
    /// <c>AddShinyMediator</c>. The DevFlow agent picks the plugin up from the app's services.
    /// </summary>
    public static IServiceCollection AddShinyMediatorDevFlow(this IServiceCollection services, Action<MediatorDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(MediatorDevFlowRecorder)))
            return services;

        var options = new MediatorDevFlowOptions();
        configure?.Invoke(options);

        services.AddSingleton(new MediatorDevFlowRecorder(services, options));
        services.Add(ServiceDescriptor.Singleton(typeof(IRequestMiddleware<,>), typeof(DevFlowRequestMiddleware<,>)));
        services.Add(ServiceDescriptor.Singleton(typeof(ICommandMiddleware<>), typeof(DevFlowCommandMiddleware<>)));
        services.Add(ServiceDescriptor.Singleton(typeof(IEventMiddleware<>), typeof(DevFlowEventMiddleware<>)));
        services.Add(ServiceDescriptor.Singleton(typeof(IStreamRequestMiddleware<,>), typeof(DevFlowStreamMiddleware<,>)));
        services.AddDevFlowExtension<MediatorDevFlowExtension>();
        return services;
    }
}
