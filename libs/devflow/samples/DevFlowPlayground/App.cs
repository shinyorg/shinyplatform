using Microsoft.Extensions.Logging;
using Shiny.Net.HttpServer;

namespace DevFlowPlayground;

public class App(MainPage page, HttpServer server, ILogger<App> logger) : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        // A MAUI app doesn't run IHostedService, so the server's autoStart has no effect here.
        _ = StartServer();
        return new(new NavigationPage(page)) { Title = "DevFlow Playground" };
    }

    async Task StartServer()
    {
        try
        {
            logger.LogInformation("Starting the HTTP server");
            await server.StartAsync();
            logger.LogInformation("HTTP server state: {State}", server.State);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "HTTP server failed to start");
        }
    }
}
