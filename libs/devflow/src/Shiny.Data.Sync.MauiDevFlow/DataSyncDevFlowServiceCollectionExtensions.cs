using Microsoft.Extensions.DependencyInjection;
using Shiny.Data.Sync.MauiDevFlow;

namespace Shiny.Data.Sync;

/// <summary>Adds the Shiny.Data.Sync DevFlow plugin.</summary>
public static class DataSyncDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Registers the DevFlow plugin that shows the sync outbox, endpoints and pulls, follows the sync
    /// engine's activity, and pulls and cancels on demand. Call it in debug builds only, before or after
    /// <c>AddDataSync</c>. The DevFlow agent picks the plugin up from the app's services.
    /// </summary>
    /// <remarks>
    /// It adds no <see cref="IDataSyncDelegate"/>: Shiny takes the first delegate's answer to
    /// <c>OnConflict</c>, so an extra one could change how the app's conflicts are resolved. The plugin reads
    /// the manager's <see cref="IDataSyncManager.Activity"/> stream instead.
    /// </remarks>
    public static IServiceCollection AddShinyDataSyncDevFlow(this IServiceCollection services, Action<DataSyncDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(DataSyncDevFlowRecorder)))
            return services;

        var options = new DataSyncDevFlowOptions();
        configure?.Invoke(options);

        services.AddSingleton(new DataSyncDevFlowRecorder(options));
        services.AddDevFlowExtension<DataSyncDevFlowExtension>();
        return services;
    }
}
