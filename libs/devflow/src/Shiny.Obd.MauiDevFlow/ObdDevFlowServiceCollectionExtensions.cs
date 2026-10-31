using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shiny.Obd.Emulator;
using Shiny.Obd.MauiDevFlow;

namespace Shiny.Obd;

/// <summary>Adds the Shiny.Obd DevFlow plugin.</summary>
public static class ObdDevFlowServiceCollectionExtensions
{
    /// <summary>
    /// Wraps the app's OBD transport so every command and reply is recorded, or with
    /// <see cref="ObdDevFlowOptions.UseEmulator"/> replaces it with an in-process ELM327 emulator, and registers
    /// the DevFlow plugin. Call it in debug builds only. The DevFlow agent picks the plugin up from the app's
    /// services.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Call it after</b> <c>AddShinyObdBluetoothLE</c>, <c>AddShinyObdWifi</c> or <c>AddShinyObdSerial</c>.
    /// Those register the transport with <c>TryAdd</c>, so a wrapper registered first would stop the real
    /// transport being added at all; this call therefore wraps whatever transport is registered when it runs.
    /// Called first, it records nothing and the <c>status</c> tool says so.
    /// </para>
    /// <para>
    /// With <see cref="ObdDevFlowOptions.UseEmulator"/> the order does not matter: the app's transport is
    /// removed now, and one registered later is not added because the emulator's is already there. The
    /// emulator's state, ELM327 responder and scenario player are registered the way <c>AddObdEmulator</c>
    /// registers them, so an emulator screen in the app shows the same car.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddShinyObdDevFlow(this IServiceCollection services, Action<ObdDevFlowOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(ObdDevFlowRecorder)))
            return services;

        var options = new ObdDevFlowOptions();
        configure?.Invoke(options);
        var recorder = new ObdDevFlowRecorder(options);
        services.AddSingleton(recorder);

        if (options.UseEmulator)
        {
            // Captured here, as AddObdEmulator does: registration runs on the UI thread in a MAUI app.
            services.TryAddSingleton<IObdEmulatorDispatcher>(new SynchronizationContextDispatcher());
            services.TryAddSingleton<ObdEmulatorState>();
            services.TryAddSingleton<Elm327Responder>();
            services.TryAddSingleton<DrivingScenarioPlayer>();

            services.RemoveAll<IObdTransport>();
            services.AddSingleton<IObdTransport>(sp =>
            {
                recorder.Transport = nameof(EmulatorObdTransport);
                return new DevFlowObdTransport(new EmulatorObdTransport(sp.GetRequiredService<Elm327Responder>()), recorder);
            });
            services.TryAddSingleton<IObdConnection>(sp => new ObdConnection(sp.GetRequiredService<IObdTransport>()));
        }
        else
        {
            WrapTransport(services, recorder);
        }

        services.AddDevFlowExtension<ObdDevFlowExtension>();
        return services;
    }

    /// <summary>
    /// Replaces the transport registration in effect with a singleton wrapper around it. If the transport
    /// cannot be created, the reason is kept for <c>status</c> and the app sees the same exception it would
    /// have without the plugin.
    /// </summary>
    static void WrapTransport(IServiceCollection services, ObdDevFlowRecorder recorder)
    {
        var registration = services.LastOrDefault(d => d.ServiceType == typeof(IObdTransport) && !d.IsKeyedService);
        if (registration is null)
            return;

        services.Remove(registration);
        services.AddSingleton<IObdTransport>(sp =>
        {
            IObdTransport inner;
            try
            {
                inner = registration.ImplementationInstance as IObdTransport
                    ?? (IObdTransport?)registration.ImplementationFactory?.Invoke(sp)
                    ?? (IObdTransport)ActivatorUtilities.CreateInstance(sp, registration.ImplementationType!);
            }
            catch (Exception ex)
            {
                recorder.TransportError = $"{ex.GetType().Name}: {ex.Message}";
                throw;
            }
            recorder.Transport = inner.GetType().Name;
            return new DevFlowObdTransport(inner, recorder);
        });
    }
}
