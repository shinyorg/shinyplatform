using Microsoft.Extensions.DependencyInjection;
using Shiny.FileSystem.MauiDevFlow;

namespace Shiny;

/// <summary>Adds the file system DevFlow plugin.</summary>
public static class FileSystemDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Registers the DevFlow plugin that browses, reads and changes the files in the app's data, cache,
    /// documents and temp folders. Call it in debug builds only. The DevFlow agent picks the plugin up from
    /// the app's services.
    /// </summary>
    public static IServiceCollection AddShinyFileSystemDevFlow(this IServiceCollection services, Action<FileSystemDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(FileSystemDevFlowOptions)))
            return services;

        var options = new FileSystemDevFlowOptions();
        configure?.Invoke(options);

        services.AddSingleton(options);
        services.AddDevFlowExtension<FileSystemDevFlowExtension>();
        return services;
    }
}
