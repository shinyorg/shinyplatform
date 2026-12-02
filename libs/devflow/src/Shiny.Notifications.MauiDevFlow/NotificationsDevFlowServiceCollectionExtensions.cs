using Microsoft.Extensions.DependencyInjection;
using Shiny.Notifications.MauiDevFlow;

namespace Shiny.Notifications;

/// <summary>Adds the Shiny.Notifications DevFlow plugin.</summary>
public static class NotificationsDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Records notification taps through an extra <see cref="INotificationDelegate"/>, wraps the app's
    /// <see cref="INotificationManager"/> so every notification it sends or cancels is recorded, and
    /// registers the DevFlow plugin that serves them. Call it in debug builds only, after
    /// <c>AddNotifications</c>: called before it, there is no manager to wrap yet, so taps and the
    /// plugin's own sends are still recorded but the app's are not, and the <c>status</c> tool says so.
    /// </summary>
    public static IServiceCollection AddShinyNotificationsDevFlow(this IServiceCollection services, Action<NotificationsDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(NotificationsDevFlowRecorder)))
            return services;

        var options = new NotificationsDevFlowOptions();
        configure?.Invoke(options);
        var recorder = new NotificationsDevFlowRecorder(options);

        services.AddSingleton(recorder);
        services.AddSingleton<INotificationDelegate>(new DevFlowNotificationDelegate(recorder));

        var registration = services.LastOrDefault(d => d.ServiceType == typeof(INotificationManager) && !d.IsKeyedService);
        if (registration is not null)
        {
            services.Remove(registration);
            services.Add(new ServiceDescriptor(
                typeof(INotificationManager),
                sp => RecordingNotificationManager.Wrap(Resolve(registration, sp), recorder),
                registration.Lifetime));
            recorder.RecordsAppCalls = true;
        }

        services.AddDevFlowExtension<NotificationsDevFlowExtension>();
        return services;
    }

    static INotificationManager Resolve(ServiceDescriptor registration, IServiceProvider services)
    {
        if (registration.ImplementationInstance is INotificationManager instance)
            return instance;
        if (registration.ImplementationFactory is { } factory)
            return (INotificationManager)factory(services);
        return (INotificationManager)ActivatorUtilities.CreateInstance(services, registration.ImplementationType!);
    }
}
