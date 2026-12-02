using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Push.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.Push. Registered by
/// <see cref="PushDevFlowServiceCollectionExtensions.AddShinyPushDevFlow"/>.
/// </summary>
public sealed class PushDevFlowExtension(PushDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.Push: permission, tokens and tags; simulated pushes, taps and token changes delivered to the app's own push delegates, so push handling can be tested without FCM or APNs; and a feed of every push event.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.push";

    const string Category = "push";

    /// <summary>Tools are published to MCP as <c>ext_push_*</c>.</summary>
    public override string? ToolPrefix => "push";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Push permission (checked, never requested), the registration token and the native token, tags when the push provider supports them, and the app's push delegates.",
            "GET",
            "/status",
            async _ => DevFlowResponse.Json(await GetStatusAsync().ConfigureAwait(false)),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "simulate_push",
            "Delivers a test push to the app's own push delegates, as Shiny does when one arrives: OnReceived, then OnEntry when tapped=true, as if the user tapped the notification. Leave out title, message and imageUri for a silent data-only push. Nothing goes through FCM or APNs, so this works on a simulator, and the delegates receive a plain PushNotification rather than the platform's subclass. Returns each delegate called and any exception it threw.",
            "POST",
            "/simulate-push",
            SimulatePushAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "title": { "type": "string" },
                    "message": { "type": "string" },
                    "imageUri": { "type": "string" },
                    "data": { "type": "object", "additionalProperties": { "type": "string" }, "description": "The push data. Non-string values are passed as their JSON text." },
                    "tapped": { "type": "boolean", "description": "Also call OnEntry, as when the user taps the notification." },
                    "received": { "type": "boolean", "description": "Call OnReceived. Defaults to true; set false with tapped=true for a tap on a notification the app was not running to receive." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "simulate_token",
            "Calls OnNewToken on the app's push delegates, as Shiny does when the registration token changes. The push manager's own token is not changed.",
            "POST",
            "/simulate-token",
            SimulateTokenAsync,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "token": { "type": "string", "description": "Defaults to a new devflow-… value." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "unregister",
            "Unregisters the app from push through the push manager. This is real: the app stops receiving pushes until it requests access again, and Shiny calls OnUnRegistered on the app's delegates.",
            "POST",
            "/unregister",
            UnregisterAsync,
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's event feed. Push registration is not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "events",
            "Pushes received, notifications tapped (entry), new tokens and unregistrations as Shiny delivers them to the app's delegates, plus the plugin's simulations with simulated=true.",
            recorder.Events,
            ["kind", "simulated", "title", "message", "token", "data", "error"]);
    }

    IPushManager? Manager => services.GetService<IPushManager>();

    internal async Task<PushStatus> GetStatusAsync()
    {
        var manager = Manager;
        var errors = new List<string>();
        AccessState? access = null;
        string[]? tags = null;

        if (manager is not null)
        {
            try
            {
                access = await manager.GetCurrentAccess().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                errors.Add($"access: {Describe.Error(ex)}");
            }
            try
            {
                tags = manager.Tags?.RegisteredTags;
            }
            catch (Exception ex)
            {
                errors.Add($"tags: {Describe.Error(ex)}");
            }
        }

        return new PushStatus(
            manager is not null,
            manager is null ? null : Describe.TypeName(manager.GetType()),
            access,
            manager?.RegistrationToken,
            manager?.NativeRegistrationToken,
            manager?.Tags is not null,
            tags,
            AppDelegates().Select(d => Describe.TypeName(d.GetType())).ToList(),
            recorder.Events.LastSequence,
            errors);
    }

    /// <summary>The app's own delegates, resolved the way Shiny resolves them, without the plugin's.</summary>
    List<IPushDelegate> AppDelegates() => services
        .GetServices<IPushDelegate>()
        .Where(d => d is not DevFlowPushDelegate)
        .ToList();

    async Task<DevFlowResponse> SimulatePushAsync(DevFlowRequest request)
    {
        var received = request.GetBool("received", defaultValue: true);
        var tapped = request.GetBool("tapped");
        if (!received && !tapped)
            return DevFlowResponse.Error("Nothing to simulate: received=false needs tapped=true.");

        var delegates = AppDelegates();
        if (delegates.Count == 0)
            return NoDelegates();

        var title = request.GetString("title");
        var message = request.GetString("message");
        var imageUri = request.GetString("imageUri");
        var push = new PushNotification(
            ReadStringMap(request, "data"),
            title is null && message is null && imageUri is null ? null : new Notification(title, message, imageUri));

        var calls = new List<DelegateCall>();
        if (received)
        {
            var receivedCalls = await CallAsync(delegates, nameof(IPushDelegate.OnReceived), d => d.OnReceived(push)).ConfigureAwait(false);
            recorder.Notification("received", push, simulated: true, receivedCalls);
            calls.AddRange(receivedCalls);
        }
        if (tapped)
        {
            var entryCalls = await CallAsync(delegates, nameof(IPushDelegate.OnEntry), d => d.OnEntry(push)).ConfigureAwait(false);
            recorder.Notification("entry", push, simulated: true, entryCalls);
            calls.AddRange(entryCalls);
        }

        return DevFlowResponse.Json(new SimulationResult(calls.Count(c => c.Error is not null), calls));
    }

    async Task<DevFlowResponse> SimulateTokenAsync(DevFlowRequest request)
    {
        var delegates = AppDelegates();
        if (delegates.Count == 0)
            return NoDelegates();

        var token = request.GetString("token") ?? $"devflow-{Guid.NewGuid():N}";
        var calls = await CallAsync(delegates, nameof(IPushDelegate.OnNewToken), d => d.OnNewToken(token)).ConfigureAwait(false);
        recorder.Token("newToken", token, simulated: true, calls);
        return DevFlowResponse.Json(new TokenSimulationResult(token, calls.Count(c => c.Error is not null), calls));
    }

    async Task<DevFlowResponse> UnregisterAsync(DevFlowRequest request)
    {
        if (Manager is not { } manager)
            return DevFlowResponse.Error("Shiny.Push is not registered in the app. Call services.AddPush().", 409);

        var token = manager.RegistrationToken;
        try
        {
            await manager.UnRegister().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return DevFlowResponse.Error($"Unregister failed: {Describe.Error(ex)}", 500);
        }
        // The manager calls OnUnRegistered on every delegate, the plugin's included, which records it.
        return DevFlowResponse.Json(new UnregisterResult(token, manager.RegistrationToken));
    }

    /// <summary>
    /// Calls every delegate concurrently and waits for all of them, as Shiny's RunDelegates does, but
    /// reports each delegate's exception instead of only logging it.
    /// </summary>
    static async Task<IReadOnlyList<DelegateCall>> CallAsync(IEnumerable<IPushDelegate> delegates, string method, Func<IPushDelegate, Task> call)
    {
        var calls = delegates.Select(async d =>
        {
            var name = Describe.TypeName(d.GetType());
            try
            {
                await call(d).ConfigureAwait(false);
                return new DelegateCall(name, method, null);
            }
            catch (Exception ex)
            {
                return new DelegateCall(name, method, Describe.Error(ex));
            }
        });
        return await Task.WhenAll(calls).ConfigureAwait(false);
    }

    /// <summary>A JSON object parameter read as string pairs. Non-string values keep their JSON text.</summary>
    static Dictionary<string, string> ReadStringMap(DevFlowRequest request, string name)
    {
        var map = new Dictionary<string, string>();
        if (request.BodyJson is not { ValueKind: JsonValueKind.Object } body)
            return map;

        foreach (var property in body.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase) || property.Value.ValueKind != JsonValueKind.Object)
                continue;

            foreach (var entry in property.Value.EnumerateObject())
                map[entry.Name] = entry.Value.ValueKind == JsonValueKind.String ? entry.Value.GetString()! : entry.Value.GetRawText();
        }
        return map;
    }

    static DevFlowResponse NoDelegates()
        => DevFlowResponse.Error("The app has no IPushDelegate to deliver to. Register one with services.AddPush<TDelegate>().", 409);
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="ManagerRegistered">True when the app registered an <see cref="IPushManager"/>.</param>
/// <param name="Manager">The push manager's type.</param>
/// <param name="Access">Push permission, as Shiny reports it.</param>
/// <param name="RegistrationToken">The token the app's backend sends pushes to (the provider's token when one is configured).</param>
/// <param name="NativeRegistrationToken">The APNs or FCM token.</param>
/// <param name="TagsSupported">Whether the push provider supports tags.</param>
/// <param name="Tags">The registered tags, when supported.</param>
/// <param name="AppDelegates">The app's push delegates, which the simulate tools call.</param>
/// <param name="EventsPublished">Sequence number of the last event.</param>
/// <param name="Errors">Anything that could not be read.</param>
public sealed record PushStatus(
    bool ManagerRegistered,
    string? Manager,
    AccessState? Access,
    string? RegistrationToken,
    string? NativeRegistrationToken,
    bool TagsSupported,
    string[]? Tags,
    IReadOnlyList<string> AppDelegates,
    long EventsPublished,
    IReadOnlyList<string> Errors);

/// <summary>Result of the <c>simulate_push</c> tool.</summary>
/// <param name="Failed">How many delegate calls threw.</param>
/// <param name="Calls">Each delegate method called, in order: every OnReceived, then every OnEntry.</param>
public sealed record SimulationResult(int Failed, IReadOnlyList<DelegateCall> Calls);

/// <summary>Result of the <c>simulate_token</c> tool.</summary>
public sealed record TokenSimulationResult(string Token, int Failed, IReadOnlyList<DelegateCall> Calls);

/// <summary>Result of the <c>unregister</c> tool.</summary>
public sealed record UnregisterResult(string? PreviousToken, string? RegistrationToken);
