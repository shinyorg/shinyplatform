using Microsoft.Extensions.DependencyInjection;
using Shiny.Net.Http.MauiDevFlow;

namespace Shiny.Net.Http;

/// <summary>Adds the Shiny.Net.Http DevFlow plugin.</summary>
public static class HttpTransfersDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Records completed and failed transfers through an extra <see cref="IHttpTransferDelegate"/>, and
    /// registers the DevFlow plugin that lists transfers, follows their progress, and cancels, pauses and
    /// resumes them. Call it in debug builds only, before or after <c>AddHttpTransfers</c> or
    /// <c>AddHttpClientTransfers</c>. The DevFlow agent picks the plugin up from the app's services.
    /// </summary>
    public static IServiceCollection AddShinyHttpTransfersDevFlow(this IServiceCollection services, Action<HttpTransfersDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(HttpTransfersDevFlowRecorder)))
            return services;

        var options = new HttpTransfersDevFlowOptions();
        configure?.Invoke(options);
        var recorder = new HttpTransfersDevFlowRecorder(options);

        services.AddSingleton(recorder);
        services.AddSingleton<IHttpTransferDelegate>(new DevFlowHttpTransferDelegate(recorder));
        services.AddDevFlowExtension<HttpTransfersDevFlowExtension>();
        return services;
    }
}
