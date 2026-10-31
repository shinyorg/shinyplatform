using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shiny.Mediator.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

public class MediatorPluginTests
{
    const string Ns = MediatorDevFlowExtension.ExtensionNamespace;

    [Fact]
    public async Task Requests_AppearInThePipelineFeed_WithHandlerAndPayload()
    {
        await using var host = Start();
        var mediator = host.Services.GetRequiredService<IMediator>();

        var (_, total) = await mediator.Request(new AddNumbers(2, 3));
        Assert.Equal(5, total);

        var evt = await host.WaitForEventAsync(Ns, "pipeline", e => e.Str("message") == nameof(AddNumbers));
        Assert.Equal("request", evt.Str("kind"));
        Assert.Equal(nameof(AddNumbersHandler), evt.Str("handler"));
        Assert.Equal("ok", evt.Str("outcome"));
        Assert.Contains("\"a\":2", evt.Str("payload"));
    }

    [Fact]
    public async Task FailedCommands_AreRecordedWithTheError_AndStillThrow()
    {
        await using var host = Start();
        var mediator = host.Services.GetRequiredService<IMediator>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => mediator.Send(new FailingCommand()));

        var evt = await host.WaitForEventAsync(Ns, "pipeline", e => e.Str("message") == nameof(FailingCommand));
        Assert.Equal("command", evt.Str("kind"));
        Assert.Equal("error", evt.Str("outcome"));
        Assert.Equal("InvalidOperationException: printer on fire", evt.Str("error"));

        var messages = await host.CallAsync(Ns, "messages", new { kind = "command" });
        var summary = Assert.Single(messages.EnumerateArray());
        Assert.Equal(1, summary.GetProperty("errors").GetInt32());
        Assert.Equal("InvalidOperationException: printer on fire", summary.Str("lastError"));
    }

    [Fact]
    public async Task Events_AreRecordedOncePerHandler()
    {
        await using var host = Start();
        var mediator = host.Services.GetRequiredService<IMediator>();

        await mediator.Publish(new OrderPlaced("A-1"));

        await host.WaitForEventAsync(Ns, "pipeline", e => e.Str("handler") == nameof(EmailOnOrderPlaced));
        await host.WaitForEventAsync(Ns, "pipeline", e => e.Str("handler") == nameof(AuditOnOrderPlaced));
    }

    [Fact]
    public async Task Streams_AreRecordedWhenTheyEnd_WithTheItemCount()
    {
        await using var host = Start();
        var mediator = host.Services.GetRequiredService<IMediator>();

        var received = new List<int>();
        await foreach (var (_, item) in mediator.Request(new CountTo(3)))
            received.Add(item);
        Assert.Equal([1, 2, 3], received);

        var evt = await host.WaitForEventAsync(Ns, "pipeline", e => e.Str("message") == nameof(CountTo));
        Assert.Equal("stream", evt.Str("kind"));
        Assert.Equal(3, evt.GetProperty("items").GetInt32());
    }

    [Fact]
    public async Task Handlers_ListsHandlersAndMiddleware()
    {
        await using var host = Start();

        var handlers = await host.CallAsync(Ns, "handlers", new { role = "handler" });
        var add = Assert.Single(handlers.EnumerateArray(), h => h.Str("message") == nameof(AddNumbers));
        Assert.Equal("request", add.Str("kind"));
        Assert.Equal("Int32", add.Str("result"));
        Assert.Equal(nameof(AddNumbersHandler), add.Str("implementation"));
        Assert.Equal(2, handlers.EnumerateArray().Count(h => h.Str("message") == nameof(OrderPlaced)));

        var middleware = await host.CallAsync(Ns, "handlers", new { role = "middleware", contains = "DevFlow" });
        Assert.Equal(4, middleware.GetArrayLength());
        Assert.All(middleware.EnumerateArray(), m => Assert.Equal("*", m.Str("message")));
    }

    [Fact]
    public async Task Status_CountsMessagesAndErrors()
    {
        await using var host = Start();
        var mediator = host.Services.GetRequiredService<IMediator>();
        await mediator.Request(new AddNumbers(1, 1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => mediator.Send(new FailingCommand()));

        var status = await host.CallAsync(Ns, "status");
        Assert.True(status.GetProperty("mediatorRegistered").GetBoolean());
        Assert.Equal(2, status.GetProperty("messagesHandled").GetInt32());
        Assert.Equal(1, status.GetProperty("errors").GetInt32());
        Assert.Equal(5, status.GetProperty("handlers").GetInt32());
    }

    [Fact]
    public async Task CaptureMessagesOff_LeavesThePayloadOut()
    {
        await using var host = Start(o => o.CaptureMessages = false);
        await host.Services.GetRequiredService<IMediator>().Request(new AddNumbers(2, 3));

        var evt = await host.WaitForEventAsync(Ns, "pipeline", e => e.Str("message") == nameof(AddNumbers));
        Assert.Null(evt.Str("payload"));
    }

    [Fact]
    public async Task FlushStores_PublishesTheFlushEvents_ThatCachesListenTo()
    {
        var store = new FakeStore();
        await using var host = Start(extra: s => s
            .AddSingleton<IEventHandler<FlushAllStoresEvent>>(store)
            .AddSingleton<IEventHandler<FlushStoresEvent>>(store));

        await host.CallAsync(Ns, "flush_stores");
        await host.CallAsync(Ns, "flush_stores", new { key = "orders/", partial = true });

        Assert.Equal(1, store.FlushedAll);
        Assert.Equal([("orders/", true)], store.Flushed);
        await host.WaitForEventAsync(Ns, "pipeline", e => e.Str("message") == nameof(FlushAllStoresEvent));
    }

    [Fact]
    public async Task Clear_EmptiesTheFeedAndTotals()
    {
        await using var host = Start();
        await host.Services.GetRequiredService<IMediator>().Request(new AddNumbers(1, 2));
        await host.WaitForEventAsync(Ns, "pipeline", _ => true);

        await host.CallAsync(Ns, "clear");

        Assert.Empty(await host.ReadStreamAsync(Ns, "pipeline"));
        Assert.Equal(0, (await host.CallAsync(Ns, "messages")).GetArrayLength());
    }

    [Fact]
    public void Registering_Twice_AddsTheMiddlewareOnce()
    {
        var services = new ServiceCollection().AddShinyMediatorDevFlow().AddShinyMediatorDevFlow();
        Assert.Single(services, d => d.ServiceType == typeof(IRequestMiddleware<,>));
    }

    static PluginHost Start(Action<MediatorDevFlowOptions>? configure = null, Action<IServiceCollection>? extra = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddShinyMediator();
        services.AddSingleton<IRequestHandler<AddNumbers, int>, AddNumbersHandler>();
        services.AddSingleton<ICommandHandler<FailingCommand>, FailingCommandHandler>();
        services.AddSingleton<IEventHandler<OrderPlaced>, EmailOnOrderPlaced>();
        services.AddSingleton<IEventHandler<OrderPlaced>, AuditOnOrderPlaced>();
        services.AddSingleton<IStreamRequestHandler<CountTo, int>, CountToHandler>();

        extra?.Invoke(services);

        // What the app adds in a debug build. The agent finds the plugin in the services.
        services.AddShinyMediatorDevFlow(configure);

        return PluginHost.Start(services.BuildServiceProvider());
    }
}

public class FakeStore : IEventHandler<FlushAllStoresEvent>, IEventHandler<FlushStoresEvent>
{
    public int FlushedAll { get; private set; }
    public List<(string Key, bool Partial)> Flushed { get; } = [];

    public Task Handle(FlushAllStoresEvent @event, IMediatorContext context, CancellationToken cancellationToken)
    {
        FlushedAll++;
        return Task.CompletedTask;
    }

    public Task Handle(FlushStoresEvent @event, IMediatorContext context, CancellationToken cancellationToken)
    {
        Flushed.Add((@event.RequestKey, @event.PartialMatch));
        return Task.CompletedTask;
    }
}

public record AddNumbers(int A, int B) : IRequest<int>;

public class AddNumbersHandler : IRequestHandler<AddNumbers, int>
{
    public Task<int> Handle(AddNumbers request, IMediatorContext context, CancellationToken cancellationToken)
        => Task.FromResult(request.A + request.B);
}

public record FailingCommand : ICommand;

public class FailingCommandHandler : ICommandHandler<FailingCommand>
{
    public Task Handle(FailingCommand command, IMediatorContext context, CancellationToken cancellationToken)
        => throw new InvalidOperationException("printer on fire");
}

public record OrderPlaced(string OrderId) : IEvent;

public class EmailOnOrderPlaced : IEventHandler<OrderPlaced>
{
    public Task Handle(OrderPlaced @event, IMediatorContext context, CancellationToken cancellationToken) => Task.CompletedTask;
}

public class AuditOnOrderPlaced : IEventHandler<OrderPlaced>
{
    public Task Handle(OrderPlaced @event, IMediatorContext context, CancellationToken cancellationToken) => Task.CompletedTask;
}

public record CountTo(int Count) : IStreamRequest<int>;

public class CountToHandler : IStreamRequestHandler<CountTo, int>
{
    public async IAsyncEnumerable<int> Handle(CountTo request, IMediatorContext context, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var i = 1; i <= request.Count; i++)
        {
            await Task.Yield();
            yield return i;
        }
    }
}
