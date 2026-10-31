using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Shiny.AppDeviceBridge.MauiDevFlow;

/// <summary>Options for the Shiny.AppDeviceBridge DevFlow plugin.</summary>
public sealed class AppDeviceBridgeDevFlowOptions
{
    readonly Dictionary<string, FireableEvent> events = new(StringComparer.Ordinal);

    /// <summary>How many traffic and host events the plugin keeps, per stream. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>
    /// Include the text of request and response bodies in traffic events, cut to <see cref="MaxBodyLength"/>. On by
    /// default. Binary bodies are never included, only their size. Bodies the app's
    /// <see cref="TrafficRecorderOptions.RedactRequestBody"/> redacts stay redacted.
    /// </summary>
    public bool CaptureBodies { get; set; } = true;

    /// <summary>Characters of each body kept in a traffic event. The <c>traffic</c> tool's detail view returns what the recorder kept.</summary>
    public int MaxBodyLength { get; set; } = 2048;

    /// <summary>
    /// Also record requests that are not the bridge server's: the web app's own files and the app's own endpoints on the
    /// same server. Off by default; the Shiny.Net.HttpServer plugin's <c>requests</c> stream covers those.
    /// </summary>
    public bool IncludeAllTraffic { get; set; }

    /// <summary>
    /// Configures the <see cref="TrafficRecorder"/> the plugin reads traffic from. It is the same recorder the app's
    /// <c>AddTrafficRecorder</c> or <c>UseTrafficMonitor</c> configures, so settings made in either place apply to both.
    /// </summary>
    public Action<TrafficRecorderOptions>? ConfigureTraffic { get; set; }

    /// <summary>
    /// Lets the <c>fire_event</c> tool send <paramref name="eventName"/> to the page, with the payload deserialized as
    /// <typeparamref name="T"/>. Use the bridge's own contract type and JSON context for an event a bridge publishes
    /// through <see cref="WebAppEventHub.Source{T}"/>, such as <c>push.received</c>.
    /// </summary>
    /// <remarks>
    /// Events a bridge maps to a native source with <see cref="WebAppEventHub.Map{T}"/> (GPS readings, battery changes)
    /// cannot be fired; <c>fire_event</c> says so.
    /// </remarks>
    public AppDeviceBridgeDevFlowOptions AddEvent<T>(string eventName, JsonTypeInfo<T> typeInfo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        ArgumentNullException.ThrowIfNull(typeInfo);
        this.events[eventName] = new FireableEvent<T>(eventName, typeInfo);
        return this;
    }

    /// <summary>
    /// Lets the <c>fire_event</c> tool send <paramref name="eventName"/> to the page with any JSON payload, as is. For
    /// events the app publishes itself as raw JSON (<c>Source&lt;JsonElement&gt;</c>), or that only the page listens for.
    /// </summary>
    public AppDeviceBridgeDevFlowOptions AddEvent(string eventName)
        => this.AddEvent(eventName, BridgeDevFlowJsonContext.Default.JsonElement);

    internal IReadOnlyDictionary<string, FireableEvent> Events => this.events;
}

/// <summary>An event the <c>fire_event</c> tool may publish, with the type its payload is read as.</summary>
abstract class FireableEvent(string name)
{
    public string Name => name;

    public abstract string PayloadType { get; }

    /// <summary>Publishes to every page stream listening, and returns how many were.</summary>
    public abstract int Publish(WebAppEventHub hub, JsonElement payload);
}

sealed class FireableEvent<T>(string name, JsonTypeInfo<T> typeInfo) : FireableEvent(name)
{
    public override string PayloadType => typeof(T) == typeof(JsonElement) ? "json" : Shiny.MauiDevFlow.Describe.TypeName(typeof(T));

    public override int Publish(WebAppEventHub hub, JsonElement payload)
    {
        // Resolved first, so a name mapped to something else fails before the payload is read.
        var source = hub.Source(this.Name, typeInfo);
        var value = payload.Deserialize(typeInfo)!;
        var listeners = source.ListenerCount;
        source.Publish(value);
        return listeners;
    }
}

[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(string))]
partial class BridgeDevFlowJsonContext : JsonSerializerContext;
