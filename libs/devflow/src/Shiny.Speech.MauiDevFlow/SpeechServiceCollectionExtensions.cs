using Microsoft.Extensions.DependencyInjection;
using Shiny.Speech.MauiDevFlow;

namespace Shiny.Speech;

/// <summary>Adds the Shiny.Speech DevFlow plugin.</summary>
public static class SpeechDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Wraps the app's speech-to-text and text-to-speech services so the plugin sees what the app hears and
    /// says and can simulate recognition, and registers the DevFlow plugin that serves them. Call it in debug
    /// builds only, before or after <c>AddSpeechServices</c>. The DevFlow agent picks the plugin up from the
    /// app's services.
    /// </summary>
    /// <remarks>
    /// The platform services are registered here the same way <c>AddSpeechToText</c> and
    /// <c>AddTextToSpeech</c> register them, so the order does not matter. A replacement registered with
    /// <c>AddSingleton</c> (a cloud provider, say) must come first: one added after this call replaces the
    /// wrapper, and the plugin then only observes it and cannot simulate.
    /// </remarks>
    public static IServiceCollection AddShinySpeechDevFlow(this IServiceCollection services, Action<SpeechDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(SpeechDevFlowRecorder)))
            return services;

        var options = new SpeechDevFlowOptions();
        configure?.Invoke(options);
        var recorder = new SpeechDevFlowRecorder(options);
        services.AddSingleton(recorder);

        // The library registers the platform services with TryAdd, so these add them only when the app has
        // not registered its own yet, and AddSpeechServices called later leaves the wrappers in place.
        services.AddSpeechToText();
        services.AddTextToSpeech();

        Decorate<ISpeechToTextService>(services, (inner, error) =>
        {
            recorder.RecognizerError = error;
            return new DevFlowSpeechToText(inner, recorder);
        });
        Decorate<ITextToSpeechService>(services, (inner, error) =>
        {
            recorder.SynthesizerError = error;
            return new DevFlowTextToSpeech(inner, recorder);
        });

        services.AddDevFlowExtension<SpeechDevFlowExtension>();
        return services;
    }

    /// <summary>
    /// Replaces the registration in effect for <typeparamref name="T"/> with a singleton wrapper around it.
    /// The wrapped service is created when the wrapper is; if that fails, the wrapper gets null and the reason
    /// rather than the app failing to resolve a speech service it had before.
    /// </summary>
    static void Decorate<T>(IServiceCollection services, Func<T?, string?, T> wrap) where T : class
    {
        var registration = services.LastOrDefault(d => d.ServiceType == typeof(T) && !d.IsKeyedService);
        if (registration is not null)
            services.Remove(registration);

        services.AddSingleton(sp =>
        {
            if (registration is null)
                return wrap(null, null);
            try
            {
                return wrap(Resolve<T>(registration, sp), null);
            }
            catch (Exception ex)
            {
                return wrap(null, $"{ex.GetType().Name}: {ex.Message}");
            }
        });
    }

    static T Resolve<T>(ServiceDescriptor registration, IServiceProvider services)
    {
        if (registration.ImplementationInstance is T instance)
            return instance;
        if (registration.ImplementationFactory is { } factory)
            return (T)factory(services);
        return (T)ActivatorUtilities.CreateInstance(services, registration.ImplementationType!);
    }
}
