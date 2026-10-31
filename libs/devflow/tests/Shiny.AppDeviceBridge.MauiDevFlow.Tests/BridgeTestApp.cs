using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Shiny.AppDeviceBridge;
using Shiny.AppDeviceBridge.MauiDevFlow;
using Shiny.AppDeviceBridge.WebView;
using Shiny.Net.HttpServer;

namespace Shiny.MauiDevFlow.Tests;

/// <summary>
/// A real bridge server on a free loopback port, registered the way an app registers it, with the plugin and a DevFlow
/// agent over it. <see cref="Http"/> calls it the way the WebView does.
/// </summary>
sealed class BridgeTestApp : IAsyncDisposable
{
    public const string BaselineResource = "Shiny.AppDeviceBridge.MauiDevFlow.Tests.baseline.zip";

    readonly ServiceProvider provider;
    readonly string directory;
    PluginHost? host;

    BridgeTestApp(ServiceProvider provider, string directory, Uri origin, HttpClient http)
    {
        this.provider = provider;
        this.directory = directory;
        Origin = origin;
        Http = http;
    }

    public Uri Origin { get; }

    /// <summary>The page's client: for a web app, holding the launch session cookie.</summary>
    public HttpClient Http { get; }

    public IServiceProvider Services => provider;

    public PluginHost Host => host ?? throw new InvalidOperationException("The agent has not started.");

    public AppDeviceBridgeServer BridgeServer => provider.GetRequiredService<AppDeviceBridgeServer>();

    public static async Task<BridgeTestApp> StartAsync(
        Action<AppDeviceBridgeDevFlowOptions>? configure = null,
        bool pluginFirst = true,
        bool registerTwice = false,
        bool withHttpServerPlugin = false,
        bool webApp = false,
        bool isDebug = true,
        bool startAgent = true)
    {
        var directory = Path.Combine(Path.GetTempPath(), "bridge-devflow-tests", Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(directory);
        var port = GetFreePort();
        var services = new ServiceCollection();

        // What the app adds in a debug build.
        if (withHttpServerPlugin)
            services.AddShinyHttpServerDevFlow();
        if (pluginFirst)
        {
            services.AddShinyAppDeviceBridgeDevFlow(configure);
            if (registerTwice)
                services.AddShinyAppDeviceBridgeDevFlow(configure);
        }

        services.AddShinyHttpServer(http =>
        {
            http.Options.Port = port;

            Action<AppDeviceBridgeBuilder> bridges = bridge => bridge
                .Configure(o =>
                {
                    o.AppId = "devflow-test";
                    o.DataDirectory = directory;
                    o.IsDebug = isDebug;
                    o.EventStreamHeartbeat = TimeSpan.FromMilliseconds(100);
                })
                .AddBridge<EchoBridge>()
                .AddBridge<SensorBridge>();

            if (webApp)
            {
                http.AddAppDeviceBridge(bridges, w =>
                {
                    w.UseBaseline(typeof(BridgeTestApp).Assembly, BaselineResource, "1.0.0");
                    w.InstallDirectory = Path.Combine(directory, "install");
                });
            }
            else
            {
                http.AddAppDeviceBridge(bridges);
            }

            // One of the app's own endpoints on the same server.
            http.Configure(server => server.MapGet("/api/orders", ctx => ctx.Response.WriteTextAsync("[]")));
        }, autoStart: false);

        if (!pluginFirst)
            services.AddShinyAppDeviceBridgeDevFlow(configure);

        var provider = services.BuildServiceProvider();
        Uri origin;
        HttpClient http;
        if (webApp)
        {
            var webAppHost = provider.GetRequiredService<WebAppHost>();
            var start = await webAppHost.StartAsync();
            origin = webAppHost.Origin!;

            // The WebView: loading the start URL exchanges the launch token for the session cookie.
            http = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer() }) { BaseAddress = origin };
            Assert.Contains("devflow baseline", await http.GetStringAsync(start));
        }
        else
        {
            origin = await provider.GetRequiredService<AppDeviceBridgeServer>().StartAsync();
            http = new HttpClient { BaseAddress = origin };
        }

        var app = new BridgeTestApp(provider, directory, origin, http);
        if (startAgent)
            app.StartAgent();
        return app;
    }

    /// <summary>Starts the DevFlow agent, as the app does once it is up.</summary>
    public void StartAgent() => host = PluginHost.Start(provider);

    public async ValueTask DisposeAsync()
    {
        Http.Dispose();

        // The agent disposes the provider, which stops the server.
        if (host is not null)
            await host.DisposeAsync();
        else
            await provider.DisposeAsync();

        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}

/// <summary>A bridge with an endpoint for each outcome, a typed event source and a native-style event.</summary>
sealed class EchoBridge : IWebAppBridge
{
    public string Name => "echo";

    public bool IsSupported => true;

    public void Map(WebAppBridgeRoutes routes)
    {
        routes
            .MapGet("/ping", WebAppBridgeResults.NoContent)
            .MapPost("/say", async ctx =>
            {
                var message = await WebAppBridgeResults.ReadBodyAsync(ctx, TestJson.Default.EchoMessage);
                if (message is null)
                {
                    await WebAppBridgeResults.BadRequest(ctx, "Expected { \"text\": \"...\" }.");
                    return;
                }
                await WebAppBridgeResults.Json(ctx, message with { Text = message.Text.ToUpperInvariant() }, TestJson.Default.EchoMessage);
            })
            .MapGet("/boom", _ => throw new InvalidOperationException("native failure"))
            .MapGet("/missing", ctx => WebAppBridgeResults.NotSupported(ctx, "Echo hardware"))
            .MapGet("/photo", ctx => ctx.Response.WriteBytesAsync(new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3, 4 }, "image/png", ctx.RequestAborted))
            .MapEvent("echo.tick", Ticks, TestJson.Default.EchoMessage);

        // Published by native code that has no event to hook, the way a Shiny delegate publishes push.received.
        routes.Events.Source("echo.said", TestJson.Default.EchoMessage);
    }

    static async IAsyncEnumerable<EchoMessage> Ticks([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            yield return new EchoMessage("tick");
        }
    }
}

/// <summary>A bridge whose native service is missing on this platform.</summary>
sealed class SensorBridge : IWebAppBridge
{
    public string Name => "sensor";

    public bool IsSupported => false;

    public void Map(WebAppBridgeRoutes routes) => routes.MapGet("/read", ctx => WebAppBridgeResults.NotSupported(ctx, "Sensor"));
}

public sealed record EchoMessage(string Text);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(EchoMessage))]
partial class TestJson : JsonSerializerContext;

/// <summary>The page's event stream, read the way an EventSource reads it.</summary>
sealed class PageEventStream : IAsyncDisposable
{
    readonly HttpResponseMessage response;
    readonly StreamReader reader;

    PageEventStream(HttpResponseMessage response, StreamReader reader)
    {
        this.response = response;
        this.reader = reader;
    }

    public static async Task<PageEventStream> OpenAsync(HttpClient http, string topics)
    {
        var response = await http.GetAsync($"/_bridge/events?topics={topics}", HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        return new PageEventStream(response, new StreamReader(await response.Content.ReadAsStreamAsync()));
    }

    /// <summary>The data of the next event named <paramref name="name"/>.</summary>
    public async Task<string> ReadEventAsync(string name, int timeoutMs = 5000)
    {
        using var timeout = new CancellationTokenSource(timeoutMs);
        string? current = null;
        while (true)
        {
            var line = await reader.ReadLineAsync(timeout.Token) ?? throw new EndOfStreamException();
            if (line.StartsWith("event:", StringComparison.Ordinal))
                current = line["event:".Length..].Trim();
            else if (line.StartsWith("data:", StringComparison.Ordinal) && current == name)
                return line["data:".Length..].Trim();
            else if (line.Length == 0)
                current = null;
        }
    }

    public ValueTask DisposeAsync()
    {
        reader.Dispose();
        response.Dispose();
        return ValueTask.CompletedTask;
    }
}
