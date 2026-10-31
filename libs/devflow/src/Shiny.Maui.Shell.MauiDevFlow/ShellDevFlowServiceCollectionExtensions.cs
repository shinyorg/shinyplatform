using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Hosting;
using Shiny.Maui.Shell.MauiDevFlow;

namespace Shiny;

/// <summary>Adds the Shiny.Maui.Shell DevFlow plugin.</summary>
public static class ShellDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Wraps the app's <see cref="INavigator"/> and <see cref="IDialogs"/> so every navigation and dialog is
    /// recorded, adds an interceptor that only records (see <see cref="ShellDevFlowOptions.ObserveInterceptors"/>),
    /// and registers the DevFlow plugin that serves them. Call it in debug builds only, after
    /// <c>UseShinyShell</c>: called before, there is nothing to wrap yet, and the plugin only observes
    /// navigation events (the <c>status</c> tool says so).
    /// </summary>
    public static IServiceCollection AddShinyMauiShellDevFlow(this IServiceCollection services, Action<ShellDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(ShellDevFlowRecorder)))
            return services;

        var options = new ShellDevFlowOptions();
        configure?.Invoke(options);
        var recorder = new ShellDevFlowRecorder(options);

        services.AddSingleton(recorder);
        services.AddSingleton(sp => new ShellRouteCatalog(services, options, sp));

        Decorate<INavigator>(services, (inner, _) => new DevFlowNavigator(inner, recorder));
        Decorate<IDialogs>(services, (inner, _) => new DevFlowDialogs(inner, recorder));

        if (options.ObserveInterceptors)
            services.AddSingleton<INavigationInterceptor>(sp => new DevFlowNavigationInterceptor(recorder, sp));

        // Creates the wrapper at startup, so navigation before anything else resolves INavigator is recorded.
        services.AddSingleton<IMauiInitializeService>(new NavigatorActivator());

        services.AddDevFlowExtension<ShellDevFlowExtension>();
        return services;
    }

    /// <summary>Replaces the registration in effect for <typeparamref name="T"/> with a wrapper around it, keeping its lifetime.</summary>
    static void Decorate<T>(IServiceCollection services, Func<T, IServiceProvider, T> wrap) where T : class
    {
        var registration = services.LastOrDefault(d => d.ServiceType == typeof(T) && !d.IsKeyedService);
        if (registration is null)
            return;

        services.Remove(registration);
        services.Add(new ServiceDescriptor(typeof(T), sp => wrap(Resolve<T>(registration, sp), sp), registration.Lifetime));
    }

    static T Resolve<T>(ServiceDescriptor registration, IServiceProvider services)
    {
        if (registration.ImplementationInstance is T instance)
            return instance;
        if (registration.ImplementationFactory is { } factory)
            return (T)factory(services);
        return (T)ActivatorUtilities.CreateInstance(services, registration.ImplementationType!);
    }

    sealed class NavigatorActivator : IMauiInitializeService
    {
        public void Initialize(IServiceProvider services)
        {
            try
            {
                services.GetService<INavigator>();
            }
            catch (Exception)
            {
                // The app resolves it again and gets the real error.
            }
        }
    }
}
