using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Mediator.MauiDevFlow;

/// <summary>
/// Records what flows through the mediator. A singleton from app startup, so messages sent before the
/// DevFlow agent starts are kept.
/// </summary>
public sealed class MediatorDevFlowRecorder
{
    readonly ConcurrentDictionary<(string Kind, Type Message), MessageStats> stats = new();
    readonly IServiceCollection services;

    internal MediatorDevFlowRecorder(IServiceCollection services, MediatorDevFlowOptions options)
    {
        this.services = services;
        Options = options;
        Events = new DevFlowEventStream<PipelineEvent>(options.Capacity);
    }

    internal MediatorDevFlowOptions Options { get; }

    /// <summary>Every message the mediator handled, oldest first.</summary>
    public DevFlowEventStream<PipelineEvent> Events { get; }

    internal void Record(string kind, IMediatorContext context, TimeSpan elapsed, Exception? exception, int? items = null)
    {
        var messageType = context.Message.GetType();
        var outcome = exception switch
        {
            null => "ok",
            OperationCanceledException => "cancelled",
            _ => "error"
        };
        var cache = context.Cache();
        var offline = context.TryGetValue<object>("Offline");

        Events.Publish(new PipelineEvent(
            kind,
            Describe.TypeName(messageType),
            context.MessageHandler is { } handler ? Describe.TypeName(handler.GetType()) : null,
            Describe.Milliseconds(elapsed),
            outcome,
            cache is null ? null : cache.IsHit ? "hit" : "miss",
            cache?.RequestKey,
            offline is not null,
            items,
            Describe.Error(exception),
            Options.CaptureMessages ? Describe.Json(context.Message, Options.MaxMessageLength) : null,
            context.Id,
            context.Parent?.Id));

        var entry = stats.GetOrAdd((kind, messageType), _ => new MessageStats());
        entry.Add(elapsed, exception);
    }

    internal IReadOnlyList<MessageSummary> GetMessages(string? kind, string? contains) => stats
        .Where(s => kind is null || s.Key.Kind == kind)
        .Select(s => s.Value.Summarize(s.Key.Kind, Describe.TypeName(s.Key.Message)))
        .Where(s => s.Message.Matches(contains))
        .OrderByDescending(s => s.LastAt)
        .ToList();

    internal int MessageCount => stats.Values.Sum(s => s.Count);

    internal int ErrorCount => stats.Values.Sum(s => s.Errors);

    internal void Clear()
    {
        stats.Clear();
        Events.Clear();
    }

    /// <summary>
    /// Handlers and middleware registered in the app's services. The collection is read when asked, so
    /// registrations made after this plugin's are included.
    /// </summary>
    internal IReadOnlyList<Registration> GetRegistrations() => services
        .Select(Registration.From)
        .OfType<Registration>()
        .ToList();

    sealed class MessageStats
    {
        readonly object gate = new();
        public int Count;
        public int Errors;
        double totalMs;
        double maxMs;
        DateTimeOffset lastAt;
        string? lastError;

        public void Add(TimeSpan elapsed, Exception? exception)
        {
            lock (gate)
            {
                Count++;
                var ms = elapsed.TotalMilliseconds;
                totalMs += ms;
                maxMs = Math.Max(maxMs, ms);
                lastAt = DateTimeOffset.UtcNow;
                if (exception is not null && exception is not OperationCanceledException)
                {
                    Errors++;
                    lastError = Describe.Error(exception);
                }
            }
        }

        public MessageSummary Summarize(string kind, string message)
        {
            lock (gate)
            {
                return new MessageSummary(
                    kind,
                    message,
                    Count,
                    Errors,
                    Math.Round(totalMs / Math.Max(1, Count), 2),
                    Math.Round(maxMs, 2),
                    lastAt,
                    lastError);
            }
        }
    }
}

/// <summary>One message handled by the mediator.</summary>
/// <param name="Kind"><c>request</c>, <c>command</c>, <c>event</c> or <c>stream</c>.</param>
/// <param name="Message">The message type.</param>
/// <param name="Handler">The handler that ran. Events produce one entry per handler.</param>
/// <param name="DurationMs">Time spent in the pipeline, including middleware.</param>
/// <param name="Outcome"><c>ok</c>, <c>error</c> or <c>cancelled</c>.</param>
/// <param name="Cache"><c>hit</c> or <c>miss</c> when the caching middleware was involved.</param>
/// <param name="CacheKey">The cache key, when cached.</param>
/// <param name="Offline">True when the result came from offline storage.</param>
/// <param name="Items">For streams, how many items were produced.</param>
/// <param name="Error">The exception, when the outcome is an error.</param>
/// <param name="Payload">The message as JSON, when capture is on.</param>
/// <param name="ContextId">The mediator context id.</param>
/// <param name="ParentId">The parent context id, for messages sent from inside a handler.</param>
public sealed record PipelineEvent(
    string Kind,
    string Message,
    string? Handler,
    double DurationMs,
    string Outcome,
    string? Cache,
    string? CacheKey,
    bool Offline,
    int? Items,
    string? Error,
    string? Payload,
    Guid ContextId,
    Guid? ParentId);

/// <summary>Totals for one message type, from the <c>messages</c> tool.</summary>
public sealed record MessageSummary(
    string Kind,
    string Message,
    int Count,
    int Errors,
    double AverageMs,
    double MaxMs,
    DateTimeOffset LastAt,
    string? LastError);

/// <summary>A handler or middleware registration, from the <c>handlers</c> tool.</summary>
/// <param name="Role"><c>handler</c> or <c>middleware</c>.</param>
/// <param name="Kind"><c>request</c>, <c>command</c>, <c>event</c> or <c>stream</c>.</param>
/// <param name="Message">The message type, or <c>*</c> for middleware that applies to every message.</param>
/// <param name="Result">The result type, for requests and streams.</param>
/// <param name="Implementation">The registered type, or <c>(factory)</c> when created by a factory.</param>
/// <param name="Lifetime">The DI lifetime.</param>
public sealed record Registration(string Role, string Kind, string Message, string? Result, string Implementation, string Lifetime)
{
    static readonly Dictionary<Type, (string Role, string Kind)> Known = new()
    {
        [typeof(IRequestHandler<,>)] = ("handler", "request"),
        [typeof(ICommandHandler<>)] = ("handler", "command"),
        [typeof(IEventHandler<>)] = ("handler", "event"),
        [typeof(IStreamRequestHandler<,>)] = ("handler", "stream"),
        [typeof(IRequestMiddleware<,>)] = ("middleware", "request"),
        [typeof(ICommandMiddleware<>)] = ("middleware", "command"),
        [typeof(IEventMiddleware<>)] = ("middleware", "event"),
        [typeof(IStreamRequestMiddleware<,>)] = ("middleware", "stream")
    };

    internal static Registration? From(ServiceDescriptor descriptor)
    {
        var service = descriptor.ServiceType;
        if (!service.IsGenericType)
            return null;

        var definition = service.IsGenericTypeDefinition ? service : service.GetGenericTypeDefinition();
        if (!Known.TryGetValue(definition, out var known))
            return null;

        var open = service.IsGenericTypeDefinition;
        var arguments = open ? [] : service.GetGenericArguments();
        var implementation = descriptor.IsKeyedService
            ? descriptor.KeyedImplementationType ?? descriptor.KeyedImplementationInstance?.GetType()
            : descriptor.ImplementationType ?? descriptor.ImplementationInstance?.GetType();

        return new Registration(
            known.Role,
            known.Kind,
            open ? "*" : Describe.TypeName(arguments[0]),
            arguments.Length > 1 ? Describe.TypeName(arguments[1]) : null,
            implementation is null ? "(factory)" : Describe.TypeName(implementation),
            descriptor.Lifetime.ToString());
    }
}
