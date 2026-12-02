using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Shiny.Jobs;
using Shiny.Locations;
using Shiny.Net.Http;
using Shiny.Mediator;

namespace DevFlowPlayground;

public record GetForecast(string City) : IRequest<Forecast>;

public record Forecast(string City, int Celsius, string Summary);

public class GetForecastHandler : IRequestHandler<GetForecast, Forecast>
{
    public async Task<Forecast> Handle(GetForecast request, IMediatorContext context, CancellationToken cancellationToken)
    {
        await Task.Delay(Random.Shared.Next(20, 120), cancellationToken);
        if (string.IsNullOrWhiteSpace(request.City))
            throw new ArgumentException("A city is required.");
        return new Forecast(request.City, Random.Shared.Next(-5, 30), "Partly cloudy");
    }
}

public record SaveNote(string Text) : ICommand;

public class SaveNoteHandler : ICommandHandler<SaveNote>
{
    public static List<string> Notes { get; } = [];

    public Task Handle(SaveNote command, IMediatorContext context, CancellationToken cancellationToken)
    {
        Notes.Add(command.Text);
        return Task.CompletedTask;
    }
}

public class CleanupJob : IJob
{
    public async Task Run(CancellationToken cancelToken)
    {
        await Task.Delay(200, cancelToken);
        SaveNoteHandler.Notes.Clear();
    }
}

/// <summary>
/// Answers without a model: asks for the weather tool when the user mentions weather, otherwise echoes.
/// </summary>
public class OfflineChatClient : IChatClient
{
    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        var lastUser = list.LastOrDefault(m => m.Role == ChatRole.User)?.Text ?? "";
        var toolResult = list.LastOrDefault()?.Contents.OfType<FunctionResultContent>().FirstOrDefault();

        await Task.Delay(150, cancellationToken);
        if (toolResult is not null)
        {
            yield return Update(new TextContent($"Here's the weather: {toolResult.Result}"));
        }
        else if (lastUser.Contains("weather", StringComparison.OrdinalIgnoreCase))
        {
            yield return Update(new FunctionCallContent(Guid.NewGuid().ToString("N"), "get_weather",
                new Dictionary<string, object?> { ["city"] = "Toronto" }));
        }
        else
        {
            foreach (var word in $"You said: {lastUser}".Split(' '))
            {
                yield return Update(new TextContent(word + " "));
                await Task.Delay(20, cancellationToken);
            }
        }
        yield return Update(new UsageContent(new UsageDetails { InputTokenCount = 40 + list.Count * 10, OutputTokenCount = 12 }));
    }

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => await GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken);

    public object? GetService(Type serviceType, object? serviceKey = null) => serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }

    static ChatResponseUpdate Update(AIContent content) => new(ChatRole.Assistant, [content]) { ModelId = "offline" };
}

public record SavedNote(string Id, string Text, DateTimeOffset SavedAt);

/// <summary>What the app's Shiny delegates last heard, shown on the main page.</summary>
public static class AppActivity
{
    public static event Action<string>? Changed;

    public static void Report(string text) => Changed?.Invoke(text);
}

public class AppGpsDelegate : IGpsDelegate
{
    public Task OnReading(GpsReading reading)
    {
        AppActivity.Report($"GPS: {reading.Position.Latitude:F4}, {reading.Position.Longitude:F4}");
        return Task.CompletedTask;
    }
}

public class AppGeofenceDelegate : IGeofenceDelegate
{
    public Task OnStatusChanged(GeofenceState newStatus, GeofenceRegion region)
    {
        AppActivity.Report($"Geofence {region.Identifier}: {newStatus}");
        return Task.CompletedTask;
    }
}

public class AppTransferDelegate : IHttpTransferDelegate
{
    public Task OnCompleted(HttpTransferRequest request)
    {
        AppActivity.Report($"Transfer {request.Identifier} completed");
        return Task.CompletedTask;
    }

    public Task OnError(HttpTransferRequest request, int statusCode, Exception ex)
    {
        AppActivity.Report($"Transfer {request.Identifier} failed ({statusCode}): {ex.Message}");
        return Task.CompletedTask;
    }
}
