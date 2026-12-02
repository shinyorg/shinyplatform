using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.Maui.DevFlow.Agent.Core;
using Microsoft.Maui.DevFlow.Driver;

namespace Shiny.MauiDevFlow.Tests;

/// <summary>
/// Runs the plugins registered in an app's services inside a real DevFlow agent, and reads them back
/// through <see cref="AgentClient"/> the way the CLI and MCP server do.
/// </summary>
sealed class PluginHost : IAsyncDisposable
{
    readonly DevFlowAgentService agent;

    PluginHost(IServiceProvider services, DevFlowAgentService agent, AgentClient client)
    {
        Services = services;
        this.agent = agent;
        Client = client;
    }

    public IServiceProvider Services { get; }
    public AgentClient Client { get; }

    /// <summary>Starts an agent over <paramref name="services"/>. No plugin is added to the agent options.</summary>
    public static PluginHost Start(IServiceProvider services)
    {
        var port = GetFreePort();
        // The lease is a CLI concern; tests call write tools directly.
        var agent = new DevFlowAgentService(new AgentOptions { Port = port, Services = services, RequireMutationLease = false });
        agent.StartServerOnly(null);
        return new PluginHost(services, agent, new AgentClient("localhost", port));
    }

    /// <summary>The plugin's descriptor, failing the test if it did not load or is faulted.</summary>
    public async Task<ExtensionDescriptor> GetExtensionAsync(string @namespace)
    {
        var extensions = await Client.GetExtensionsAsync();
        if (!extensions.TryGetValue(@namespace, out var descriptor))
        {
            var errors = await Client.GetExtensionErrorsAsync();
            throw new Xunit.Sdk.XunitException(
                $"Extension {@namespace} is not loaded. Load errors: {string.Join("; ", errors.Select(e => $"{e.Extension}: {e.Error}"))}");
        }
        Assert.Null(descriptor.Error);
        return descriptor;
    }

    /// <summary>Calls a tool by name and returns its JSON result.</summary>
    public async Task<JsonElement> CallAsync(string @namespace, string tool, object? parameters = null)
    {
        var descriptor = await GetExtensionAsync(@namespace);
        var info = descriptor.Tools.SingleOrDefault(t => t.Name == tool)
            ?? throw new Xunit.Sdk.XunitException($"{@namespace} has no tool '{tool}'. Tools: {string.Join(", ", descriptor.Tools.Select(t => t.Name))}");
        JsonElement? body = parameters is null ? null : JsonSerializer.SerializeToElement(parameters, JsonSerializerOptions.Web);
        var json = await Client.CallExtensionToolAsync(info.Method, info.Path, body);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    /// <summary>Every event currently in a stream, oldest first.</summary>
    public async Task<IReadOnlyList<JsonElement>> ReadStreamAsync(string @namespace, string stream, long since = 0)
    {
        var page = await Client.GetExtensionEventsAsync(@namespace, stream, since, limit: 1000);
        return page.Events.Select(e => e.Data).ToList();
    }

    /// <summary>Polls a stream until an event matches, so tests don't depend on timing.</summary>
    public async Task<JsonElement> WaitForEventAsync(string @namespace, string stream, Func<JsonElement, bool> match, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (true)
        {
            var events = await ReadStreamAsync(@namespace, stream);
            foreach (var evt in events)
            {
                if (match(evt))
                    return evt;
            }
            if (DateTime.UtcNow > deadline)
                throw new Xunit.Sdk.XunitException(
                    $"No matching event in {@namespace}/{stream}. Events: {string.Join(Environment.NewLine, events.Select(e => e.GetRawText()))}");
            await Task.Delay(50);
        }
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await agent.StopAsync();
        agent.Dispose();
        if (Services is IAsyncDisposable disposable)
            await disposable.DisposeAsync();
    }

    static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}

static class JsonAssertions
{
    public static string? Str(this JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : null;
}
