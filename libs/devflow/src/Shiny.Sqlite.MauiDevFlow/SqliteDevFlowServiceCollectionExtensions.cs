using Microsoft.Extensions.DependencyInjection;
using Shiny.Sqlite.MauiDevFlow;

namespace Shiny;

/// <summary>Adds the SQLite DevFlow plugin.</summary>
public static class SqliteDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Registers the DevFlow plugin that finds the app's SQLite databases and reads and changes them while
    /// the app uses them. Call it in debug builds only. The DevFlow agent picks the plugin up from the app's
    /// services.
    /// </summary>
    /// <remarks>
    /// The plugin brings no native SQLite. It uses the SQLitePCLRaw provider the app already initialized (for
    /// example through sqlite-net, Microsoft.Data.Sqlite or Shiny.DocumentDb.Sqlite), so it reads and writes
    /// the files with the same SQLite library the app does.
    /// </remarks>
    public static IServiceCollection AddShinySqliteDevFlow(this IServiceCollection services, Action<SqliteDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(SqliteDevFlowOptions)))
            return services;

        var options = new SqliteDevFlowOptions();
        configure?.Invoke(options);

        services.AddSingleton(options);
        services.AddDevFlowExtension<SqliteDevFlowExtension>();
        return services;
    }
}
