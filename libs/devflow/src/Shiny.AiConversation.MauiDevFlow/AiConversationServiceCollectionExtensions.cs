using Microsoft.Extensions.DependencyInjection;
using Shiny.AiConversation.MauiDevFlow;

namespace Shiny.AiConversation;

/// <summary>Adds the Shiny.AiConversation DevFlow plugin.</summary>
public static class AiConversationDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Records sessions, turns, tool calls and model requests, and voice activity when
    /// Shiny.AiConversation.Voice is registered, and registers the DevFlow plugin that serves them. Call it in
    /// debug builds only, after <c>AddShinyAiConversation</c>. The DevFlow agent picks the plugin up from the
    /// app's services.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <c>AddShinyAiConversation</c> has not been called yet. The plugin wraps the chat client provider it
    /// registers; registering the wrapper first would stop the app's own provider from being registered.
    /// </exception>
    public static IServiceCollection AddShinyAiConversationDevFlow(this IServiceCollection services, Action<AiConversationDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(AiConversationDevFlowRecorder)))
            return services;

        var provider = services.LastOrDefault(d => d.ServiceType == typeof(IChatClientProvider) && !d.IsKeyedService)
            ?? throw new InvalidOperationException(
                "Call AddShinyAiConversation() before AddShinyAiConversationDevFlow(). The plugin wraps the chat client provider AddShinyAiConversation registers.");

        var options = new AiConversationDevFlowOptions();
        configure?.Invoke(options);
        var recorder = new AiConversationDevFlowRecorder(options);
        services.AddSingleton(recorder);

        services.Remove(provider);
        services.Add(ServiceDescriptor.Describe(
            typeof(IChatClientProvider),
            sp => new DevFlowChatClientProvider(Resolve(provider, sp), recorder),
            provider.Lifetime));
        services.AddSingleton<ISessionInterceptor>(new DevFlowSessionInterceptor(recorder));

        // Voice is optional and may be registered before or after; the plugin looks for it when the agent starts.
        services.AddDevFlowExtension<AiConversationDevFlowExtension>();
        return services;
    }

    static IChatClientProvider Resolve(ServiceDescriptor registration, IServiceProvider services)
    {
        if (registration.ImplementationInstance is IChatClientProvider instance)
            return instance;
        if (registration.ImplementationFactory is { } factory)
            return (IChatClientProvider)factory(services);
        return (IChatClientProvider)ActivatorUtilities.CreateInstance(services, registration.ImplementationType!);
    }
}
