using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Shiny;
using Shiny.AiConversation;
using Shiny.DocumentDb;
using Shiny.DocumentDb.Sqlite;
using Shiny.Locations;
using Shiny.Net.Http;
using Shiny.Obd;
using Shiny.Jobs;
using Shiny.Mediator;
using Shiny.Net.HttpServer;
using Shiny.Notifications;
using Shiny.Speech;
#if DEBUG
using Microsoft.Maui.DevFlow.Agent;
#endif

namespace DevFlowPlayground;

public static class MauiProgram
{
    public const int ServerPort = 5080;

    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>().UseShiny();

#if DEBUG
        // The plugins. HttpServer's must come before the app's server so it sees every request.
        builder.Services.AddShinyMediatorDevFlow();
        builder.Services.AddShinyHttpServerDevFlow(o => o.IgnorePaths.Add("/health"));
        builder.Services.AddShinySpeechDevFlow();
#endif

        // The app's own use of each library.
        builder.Services.AddShinyMediator();
        builder.Services.AddSingleton<IRequestHandler<GetForecast, Forecast>, GetForecastHandler>();
        builder.Services.AddSingleton<ICommandHandler<SaveNote>, SaveNoteHandler>();

        builder.Services.AddShinyHttpServer(server =>
        {
            server.Options.Port = ServerPort;
            server.Configure(app =>
            {
                app.MapGet("/hello", ctx => ctx.Response.WriteTextAsync("Hello from the playground"));
                app.MapGet("/health", ctx => ctx.Response.WriteTextAsync("ok"));
                app.MapGet("/notes/{id}", ctx => ctx.Response.WriteTextAsync($"note {ctx.Request.RouteValues["id"]}"));
                app.MapGet("/boom", _ => throw new InvalidOperationException("The playground broke on purpose"));
            });
        }, autoStart: false);

        builder.Services.AddSpeechServices();

        // An offline chat client, so the AI conversation works without a model or a key.
        builder.Services.AddSingleton<IChatClient, OfflineChatClient>();
        builder.Services.AddShinyAiConversation(o => o
            .AddTool(AIFunctionFactory.Create(
                (string city) => $"It's 18°C and clear in {city}.",
                "get_weather",
                "Gets the current weather for a city")));
        builder.Services.AddShinyAiConversationVoice();

        builder.Services.AddJob<CleanupJob>();
        builder.Services.AddNotifications();

        builder.Services.AddDocumentStore(o => o.DatabaseProvider =
            new SqliteDatabaseProvider($"Data Source={Path.Combine(FileSystem.AppDataDirectory, "playground.db")}"));
        builder.Services.AddGps<AppGpsDelegate>();
        builder.Services.AddGeofencing<AppGeofenceDelegate>();
        builder.Services.AddHttpTransfers<AppTransferDelegate>();

#if DEBUG
        // AiConversation's plugin wraps the chat client provider, so it comes after AddShinyAiConversation.
        builder.Services.AddShinyAiConversationDevFlow();
        builder.Services.AddShinyJobsDevFlow();
        builder.Services.AddShinyNotificationsDevFlow();
        builder.Services.AddShinyDocumentDbDevFlow();
        builder.Services.AddShinyLocationsDevFlow();
        builder.Services.AddShinyHttpTransfersDevFlow();
        // App storage, and the DocumentDb store's SQLite file through the app's own SQLite provider.
        builder.Services.AddShinyFileSystemDevFlow();
        builder.Services.AddShinySqliteDevFlow();
        // No OBD adapter here: the plugin's emulator gives the app a virtual car.
        builder.Services.AddShinyObdDevFlow(o => o.UseEmulator = true);
        builder.AddMauiDevFlowAgent();
#endif

        builder.Services.AddSingleton<MainPage>();
        return builder.Build();
    }
}
