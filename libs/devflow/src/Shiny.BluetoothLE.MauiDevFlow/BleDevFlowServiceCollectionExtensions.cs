using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shiny.BluetoothLE.Intrastructure;
using Shiny.BluetoothLE.MauiDevFlow;

namespace Shiny.BluetoothLE;

/// <summary>Adds the Shiny.BluetoothLE DevFlow plugin.</summary>
public static class BleDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Traces Shiny's GATT operation queue, wraps the app's <see cref="IBleManager"/> so scans, connections
    /// and GATT values are recorded, observes the app's <see cref="IBleDelegate"/> callbacks, and registers
    /// the DevFlow plugin that serves them. Call it in debug builds only, after <c>AddBluetoothLE</c>: called
    /// before it, only the operation queue is traced, and the <c>status</c> tool says what is missing.
    /// The DevFlow agent picks the plugin up from the app's services.
    /// </summary>
    public static IServiceCollection AddShinyBluetoothLEDevFlow(this IServiceCollection services, Action<BleDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(BleDevFlowRecorder)))
            return services;

        var options = new BleDevFlowOptions();
        configure?.Invoke(options);
        var recorder = new BleDevFlowRecorder(options);
        services.AddSingleton(recorder);

        // Shiny registers its queue with TryAdd. Registered first, the tracer wraps Shiny's own queue and
        // AddBluetoothLE leaves it alone; registered after, it wraps whatever queue is there.
        if (!Decorate<IOperationQueue>(services, queue => new TracingOperationQueue(queue, recorder)))
        {
            services.AddSingleton<IOperationQueue>(sp => new TracingOperationQueue(
                new SemaphoreOperationQueue(sp.GetService<ILogger<SemaphoreOperationQueue>>() ?? NullLogger<SemaphoreOperationQueue>.Instance),
                recorder));
        }
        recorder.QueueTraced = true;

        recorder.ManagerMonitored = Decorate<IBleManager>(services, manager => MonitoredBleManager.Create(manager, recorder));

        // On Apple, any registered delegate turns on state restoration, and on Windows radio monitoring,
        // so the plugin only adds its delegate to an app that already has one.
        if (services.Any(d => d.ServiceType == typeof(IBleDelegate)))
        {
            services.AddSingleton<IBleDelegate>(new DevFlowBleDelegate(recorder));
            recorder.DelegateObserved = true;
        }

        services.AddDevFlowExtension<BleDevFlowExtension>();
        return services;
    }

    /// <summary>
    /// Replaces the last registration of <typeparamref name="T"/> with a decorator. The original moves to a
    /// private key, so the container still creates and disposes it as before.
    /// </summary>
    static bool Decorate<T>(IServiceCollection services, Func<T, T> decorate) where T : class
    {
        var registration = services.LastOrDefault(d => d.ServiceType == typeof(T) && !d.IsKeyedService);
        if (registration is null)
            return false;

        var key = new object();
        services.Remove(registration);
        services.Add(registration switch
        {
            { ImplementationInstance: { } instance } => new ServiceDescriptor(typeof(T), key, instance),
            { ImplementationFactory: { } factory } => new ServiceDescriptor(typeof(T), key, (sp, _) => factory(sp), registration.Lifetime),
            _ => new ServiceDescriptor(typeof(T), key, registration.ImplementationType!, registration.Lifetime)
        });
        services.Add(new ServiceDescriptor(
            typeof(T),
            sp => decorate(sp.GetRequiredKeyedService<T>(key)),
            registration.Lifetime));
        return true;
    }
}
