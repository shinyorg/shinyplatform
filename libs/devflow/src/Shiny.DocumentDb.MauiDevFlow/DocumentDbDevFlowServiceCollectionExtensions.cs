using Microsoft.Extensions.DependencyInjection;
using Shiny.DocumentDb.MauiDevFlow;

namespace Shiny.DocumentDb;

/// <summary>Adds the Shiny.DocumentDb DevFlow plugin.</summary>
public static class DocumentDbDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Records every operation the app's document stores perform, from the stores' built-in telemetry, and
    /// registers the DevFlow plugin that serves them along with collection, query and read tools. Call it in
    /// debug builds only, before or after <c>AddDocumentStore</c>. The DevFlow agent picks the plugin up from
    /// the app's services.
    /// </summary>
    /// <remarks>
    /// Nothing is added to the stores unless <see cref="DocumentDbDevFlowOptions.CapturePayloads"/> is on, in
    /// which case an <see cref="IDocumentInterceptor"/> is registered; see that option for what it changes.
    /// </remarks>
    public static IServiceCollection AddShinyDocumentDbDevFlow(this IServiceCollection services, Action<DocumentDbDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(DocumentDbDevFlowRecorder)))
            return services;

        var options = new DocumentDbDevFlowOptions();
        configure?.Invoke(options);

        services.AddSingleton(new DocumentDbDevFlowRecorder(services, options));
        if (options.CapturePayloads)
            services.AddSingleton<IDocumentInterceptor, DevFlowDocumentInterceptor>();
        services.AddDevFlowExtension<DocumentDbDevFlowExtension>();
        return services;
    }
}
