using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Mediator.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.Mediator. Registered by
/// <see cref="MediatorDevFlowServiceCollectionExtensions.AddShinyMediatorDevFlow"/>.
/// </summary>
public sealed class MediatorDevFlowExtension(MediatorDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.Mediator: a live feed of every request, command, event and stream with its handler, duration, outcome and cache state; totals per message; and the registered handlers and middleware.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.mediator";

    const string Category = "mediator";

    static readonly string[] Kinds = ["request", "command", "event", "stream"];

    /// <summary>Tools are published to MCP as <c>ext_mediator_*</c>.</summary>
    public override string? ToolPrefix => "mediator";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "How many messages the mediator has handled and how many failed since the app started, and how many handlers and middleware are registered.",
            "GET",
            "/status",
            Tool.Sync(_ => GetStatus()),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "messages",
            "Totals per message type: how many times it was handled, failures, average and slowest duration, and the last error. Use this to find slow or failing requests before reading the pipeline feed.",
            "GET",
            "/messages",
            Tool.Sync(request => recorder.GetMessages(Kind(request), request.GetString("contains"))),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "kind": { "type": "string", "enum": ["request", "command", "event", "stream"], "description": "Only this kind of message." },
                    "contains": { "type": "string", "description": "Only message types whose name contains this text." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "handlers",
            "Handlers and middleware registered with the mediator: which message each handles, the implementing type and its lifetime. Middleware that applies to every message shows the message as *.",
            "GET",
            "/handlers",
            Tool.Sync(request =>
            {
                var role = request.GetString("role");
                var kind = Kind(request);
                var contains = request.GetString("contains");
                return recorder.GetRegistrations()
                    .Where(r => role is null || r.Role.Equals(role, StringComparison.OrdinalIgnoreCase))
                    .Where(r => kind is null || r.Kind == kind)
                    .Where(r => r.Message.Matches(contains) || r.Implementation.Matches(contains));
            }),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "role": { "type": "string", "enum": ["handler", "middleware"] },
                    "kind": { "type": "string", "enum": ["request", "command", "event", "stream"] },
                    "contains": { "type": "string", "description": "Only registrations whose message or implementation type contains this text." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "flush_stores",
            "Clears the mediator's cache and offline stores, so the next request goes to its handler. Pass a key to remove only that entry, and partial=true to remove every key that starts with it.",
            "POST",
            "/flush-stores",
            async request =>
            {
                var mediator = services.GetService<IMediator>();
                if (mediator is null)
                    return DevFlowResponse.Error("Shiny.Mediator is not registered in the app.", 409);

                var key = request.GetString("key");
                if (key is null)
                    await mediator.FlushAllStores(request.CancellationToken).ConfigureAwait(false);
                else
                    await mediator.FlushStores(key, request.GetBool("partial"), request.CancellationToken).ConfigureAwait(false);

                return DevFlowResponse.Ok(key is null ? "Flushed all stores" : $"Flushed {key}");
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "key": { "type": "string", "description": "A cache key, as shown in the pipeline feed. Omit to clear everything." },
                    "partial": { "type": "boolean", "description": "Remove every key that starts with key." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's pipeline feed and totals. The mediator is not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "pipeline",
            "Every request, command, event and stream as it completes: handler, duration, outcome, cache hit or miss, and the message as JSON.",
            recorder.Events,
            ["kind", "message", "handler", "durationMs", "outcome", "cache", "error"]);
    }

    internal MediatorStatus GetStatus()
    {
        var registrations = recorder.GetRegistrations();
        return new MediatorStatus(
            services.GetService<IMediator>() is not null,
            recorder.MessageCount,
            recorder.ErrorCount,
            registrations.Count(r => r.Role == "handler"),
            registrations.Count(r => r.Role == "middleware"),
            recorder.Options.CaptureMessages,
            recorder.Events.LastSequence);
    }

    static string? Kind(DevFlowRequest request)
        => request.GetString("kind")?.ToLowerInvariant() is { } kind && Kinds.Contains(kind) ? kind : null;
}

/// <summary>Result of the <c>status</c> tool.</summary>
public sealed record MediatorStatus(
    bool MediatorRegistered,
    int MessagesHandled,
    int Errors,
    int Handlers,
    int Middleware,
    bool CapturingMessages,
    long EventsPublished);
