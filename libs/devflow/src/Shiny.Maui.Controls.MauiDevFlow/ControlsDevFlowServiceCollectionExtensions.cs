using Microsoft.Extensions.DependencyInjection;
using Shiny.Maui.Controls.Camera.Media;
using Shiny.Maui.Controls.Images;
using Shiny.Maui.Controls.MauiDevFlow;
using Shiny.Maui.Controls.Toast;

namespace Shiny;

/// <summary>Adds the Shiny.Maui.Controls DevFlow plugin.</summary>
public static class ControlsDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Wraps the app's <see cref="IMediaService"/>, <see cref="IImageService"/> and <see cref="IToaster"/> so
    /// scans, image loads and toasts are recorded and barcodes can be injected, and registers the DevFlow
    /// plugin that serves them. Call it in debug builds only, after <c>UseShinyControls</c> and
    /// <c>UseShinyCamera</c>: those register their services with <c>TryAdd</c>, so called before them there is
    /// nothing to wrap yet, and the <c>status</c> tool says which services the plugin can't see.
    /// </summary>
    public static IServiceCollection AddShinyMauiControlsDevFlow(this IServiceCollection services, Action<ControlsDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(ControlsDevFlowRecorder)))
            return services;

        var options = new ControlsDevFlowOptions();
        configure?.Invoke(options);
        var recorder = new ControlsDevFlowRecorder(options);
        services.AddSingleton(recorder);

        Decorate<IMediaService>(services, inner => new DevFlowMediaService(inner, recorder));
        Decorate<IImageService>(services, inner => new DevFlowImageService(inner, recorder));
        Decorate<IToaster>(services, inner => new DevFlowToaster(inner, recorder));

        services.AddDevFlowExtension<ControlsDevFlowExtension>();
        return services;
    }

    /// <summary>Replaces the registration in effect for <typeparamref name="T"/> with a wrapper around it, keeping its lifetime.</summary>
    static void Decorate<T>(IServiceCollection services, Func<T, T> wrap) where T : class
    {
        var registration = services.LastOrDefault(d => d.ServiceType == typeof(T) && !d.IsKeyedService);
        if (registration is null)
            return;

        services.Remove(registration);
        services.Add(new ServiceDescriptor(typeof(T), sp => wrap(Resolve<T>(registration, sp)), registration.Lifetime));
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
