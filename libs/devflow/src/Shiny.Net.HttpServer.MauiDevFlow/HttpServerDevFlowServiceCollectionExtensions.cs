using Microsoft.Extensions.DependencyInjection;
using Shiny.Net.HttpServer.MauiDevFlow;

namespace Shiny.Net.HttpServer;

/// <summary>Adds the Shiny.Net.HttpServer DevFlow plugin.</summary>
public static class HttpServerDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Records every request the HTTP server handles and its state changes, and registers the DevFlow
    /// plugin that serves them. Call it in debug builds only. The DevFlow agent picks the plugin up from
    /// the app's services.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Call this before <c>AddShinyHttpServer</c></b> or any other code that adds middleware to the
    /// server. The plugin records requests with a middleware, and the server runs middleware in the
    /// order it was added. Called first, the plugin's middleware is the outermost and sees every
    /// request, including those that authentication, CORS, rate limiting or IP filtering reject. Called
    /// after, it misses those requests and records durations without the middleware that ran outside
    /// it. The <c>status</c> tool warns when the server was registered first.
    /// </para>
    /// <para>
    /// This registers <see cref="HttpServer"/> in the services if the app has not yet, but does not
    /// start it. Starting is still up to the app (<c>AddShinyHttpServer</c> starts it with the host).
    /// </para>
    /// </remarks>
    public static IServiceCollection AddShinyHttpServerDevFlow(this IServiceCollection services, Action<HttpServerDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(HttpServerDevFlowRecorder)))
            return services;

        var options = new HttpServerDevFlowOptions();
        configure?.Invoke(options);

        var registeredAfterServer = services.Any(d => d.ServiceType == typeof(HttpServer));
        var recorder = new HttpServerDevFlowRecorder(options, registeredAfterServer);
        services.AddSingleton(recorder);

        // The builder adopts the app's server configuration when it exists, or creates the one the app's
        // AddShinyHttpServer adopts later. Either way this action runs when the server is first created.
        new ShinyHttpServerBuilder(services).Configure(recorder.Attach);

        services.AddDevFlowExtension<HttpServerDevFlowExtension>();
        return services;
    }
}
