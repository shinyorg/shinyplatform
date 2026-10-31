using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shiny.Net.HttpServer;
using Shiny.Net.HttpServer.MauiDevFlow;
using Shiny.Net.HttpServer.WebSockets;

namespace Shiny.MauiDevFlow.Tests;

public class HttpServerPluginTests
{
    const string Ns = HttpServerDevFlowExtension.ExtensionNamespace;

    [Fact]
    public async Task Requests_AreRecorded_WithStatusRouteAndCaller()
    {
        await using var app = await TestApp.StartAsync();

        var response = await app.Http.GetAsync("/items/42?view=full");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("item 42", await response.Content.ReadAsStringAsync());

        var evt = await app.Host.WaitForEventAsync(Ns, "requests", e => e.Str("path") == "/items/42");
        Assert.Equal("GET", evt.Str("method"));
        Assert.Equal("?view=full", evt.Str("query"));
        Assert.Equal("/items/{id}", evt.Str("route"));
        Assert.Equal(200, evt.GetProperty("statusCode").GetInt32());
        Assert.Equal("ok", evt.Str("outcome"));
        Assert.Equal("127.0.0.1", evt.Str("remoteIp"));
        Assert.Equal(7, evt.GetProperty("responseBytes").GetInt64());
        Assert.Null(evt.Str("error"));
        Assert.Null(evt.Str("requestHeaders"));
    }

    [Fact]
    public async Task RequestSizeAndUser_AreRecorded()
    {
        await using var app = await TestApp.StartAsync();

        var response = await app.Http.PostAsync("/me", new StringContent("hello world"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var evt = await app.Host.WaitForEventAsync(Ns, "requests", e => e.Str("path") == "/me");
        Assert.Equal("POST", evt.Str("method"));
        Assert.Equal("ada", evt.Str("user"));
        Assert.Equal(11, evt.GetProperty("requestBytes").GetInt64());
    }

    [Fact]
    public async Task UnmatchedPaths_AreRecordedAs404_WithNoRoute()
    {
        await using var app = await TestApp.StartAsync();

        var response = await app.Http.GetAsync("/nope");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var evt = await app.Host.WaitForEventAsync(Ns, "requests", e => e.Str("path") == "/nope");
        Assert.Equal(404, evt.GetProperty("statusCode").GetInt32());
        Assert.Null(evt.Str("route"));
        Assert.Equal("ok", evt.Str("outcome"));
    }

    [Fact]
    public async Task HandlerExceptions_AreRecordedAs500_AndTheClientSeesWhatItWouldWithoutThePlugin()
    {
        await using var without = await TestApp.StartAsync(withPlugin: false);
        var expected = await without.Http.GetAsync("/boom");

        await using var app = await TestApp.StartAsync();
        var actual = await app.Http.GetAsync("/boom");

        Assert.Equal(HttpStatusCode.InternalServerError, actual.StatusCode);
        Assert.Equal(expected.StatusCode, actual.StatusCode);
        Assert.Equal(await expected.Content.ReadAsStringAsync(), await actual.Content.ReadAsStringAsync());

        var evt = await app.Host.WaitForEventAsync(Ns, "requests", e => e.Str("path") == "/boom");
        Assert.Equal(500, evt.GetProperty("statusCode").GetInt32());
        Assert.Equal("error", evt.Str("outcome"));
        Assert.Equal("/boom", evt.Str("route"));
        Assert.Equal("InvalidOperationException: kaboom", evt.Str("error"));

        // The server keeps serving.
        Assert.Equal(HttpStatusCode.OK, (await app.Http.GetAsync("/hello")).StatusCode);

        var status = await app.Host.CallAsync(Ns, "status");
        Assert.Equal(1, status.GetProperty("requestsFailed").GetInt32());
    }

    [Fact]
    public async Task RegisteredFirst_TheMiddlewareSeesRequestsTheAppRejects()
    {
        await using var app = await TestApp.StartAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await app.Http.GetAsync("/blocked")).StatusCode);

        var evt = await app.Host.WaitForEventAsync(Ns, "requests", e => e.Str("path") == "/blocked");
        Assert.Equal(403, evt.GetProperty("statusCode").GetInt32());

        var status = await app.Host.CallAsync(Ns, "status");
        Assert.Null(status.Str("warning"));
    }

    [Fact]
    public async Task RegisteredAfterTheServer_RequestsTheAppRejectsAreMissed_AndStatusWarns()
    {
        await using var app = await TestApp.StartAsync(pluginFirst: false);

        Assert.Equal(HttpStatusCode.Forbidden, (await app.Http.GetAsync("/blocked")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await app.Http.GetAsync("/hello")).StatusCode);

        await app.Host.WaitForEventAsync(Ns, "requests", e => e.Str("path") == "/hello");
        Assert.DoesNotContain(await app.Host.ReadStreamAsync(Ns, "requests"), e => e.Str("path") == "/blocked");

        var status = await app.Host.CallAsync(Ns, "status");
        Assert.Contains("Call AddShinyHttpServerDevFlow first", status.Str("warning"));
    }

    [Fact]
    public async Task Routes_ListsTemplatesWithTheirPolicies()
    {
        await using var app = await TestApp.StartAsync();

        var routes = await app.Host.CallAsync(Ns, "routes");
        var templates = routes.EnumerateArray().Select(r => $"{r.Str("method")} {r.Str("template")}").ToList();
        Assert.Contains("GET /hello", templates);
        Assert.Contains("GET /items/{id}", templates);
        Assert.Contains("POST /me", templates);

        var admin = Assert.Single(routes.EnumerateArray(), r => r.Str("template") == "/admin/{id}");
        Assert.Equal("required; policies: admins", admin.Str("authorization"));
        Assert.Equal("tight", admin.Str("rateLimit"));
        Assert.Equal("disabled", admin.Str("cors"));
        Assert.Equal("1024", admin.Str("maxRequestBodySize"));
        Assert.Equal("Administer an item", admin.Str("summary"));
        Assert.Equal(["admin"], admin.GetProperty("tags").EnumerateArray().Select(t => t.GetString()));

        var filtered = await app.Host.CallAsync(Ns, "routes", new { method = "post" });
        Assert.Equal(["/me"], filtered.EnumerateArray().Select(r => r.Str("template")));

        var contains = await app.Host.CallAsync(Ns, "routes", new { contains = "ITEMS" });
        Assert.Equal(["/items/{id}"], contains.EnumerateArray().Select(r => r.Str("template")));
    }

    [Fact]
    public async Task Status_ReflectsTheRunningServer()
    {
        await using var app = await TestApp.StartAsync();

        var status = await app.Host.CallAsync(Ns, "status");
        Assert.Equal("Running", status.Str("state"));
        Assert.True(status.GetProperty("isRunning").GetBoolean());
        var url = Assert.Single(status.GetProperty("listenUrls").EnumerateArray()).GetString();
        Assert.Contains($":{app.Port}", url);
        Assert.Equal("Running", status.GetProperty("lastStateChange").Str("state"));
        Assert.Equal("Requested", status.GetProperty("lastStateChange").Str("reason"));
        Assert.Equal(6, status.GetProperty("routes").GetInt32());
        Assert.Null(status.Str("webSockets"));
        Assert.Equal($"http://127.0.0.1:{app.Port}", Assert.Single(status.GetProperty("options").GetProperty("endpoints").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task Lifecycle_IncludesTheStartBeforeTheAgentRan()
    {
        await using var app = await TestApp.StartAsync();

        var events = await app.Host.ReadStreamAsync(Ns, "lifecycle");
        Assert.Equal(
            ["Starting/Requested", "Running/Requested"],
            events.Select(e => $"{e.Str("state")}/{e.Str("reason")}"));
        Assert.All(events, e => Assert.Equal("state", e.Str("kind")));
        Assert.Contains($":{app.Port}", Assert.Single(events[^1].GetProperty("listenUrls").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task Restart_StopsAndStartsTheServer_AndTheLifecycleShowsWhy()
    {
        await using var app = await TestApp.StartAsync();

        var status = await app.Host.CallAsync(Ns, "restart");
        Assert.True(status.GetProperty("isRunning").GetBoolean());
        Assert.Equal("Restarting", status.GetProperty("lastStateChange").Str("reason"));

        var events = await app.Host.ReadStreamAsync(Ns, "lifecycle");
        Assert.Equal(
            ["Stopping/Restarting", "Stopped/Restarting", "Starting/Restarting", "Running/Restarting"],
            events.Skip(2).Select(e => $"{e.Str("state")}/{e.Str("reason")}"));

        Assert.Equal(HttpStatusCode.OK, (await app.Http.GetAsync("/hello")).StatusCode);
    }

    [Fact]
    public async Task IgnorePaths_AndIgnorePredicate_LeaveRequestsOut()
    {
        await using var app = await TestApp.StartAsync(o =>
        {
            o.IgnorePaths.Add("/health");
            o.Ignore = ctx => ctx.Request.Headers.ContainsKey("X-Probe");
        });

        Assert.Equal(HttpStatusCode.OK, (await app.Http.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await app.Http.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await app.Http.GetAsync("/healthy")).StatusCode);
        using (var probe = new HttpRequestMessage(HttpMethod.Get, "/items/1"))
        {
            probe.Headers.Add("X-Probe", "1");
            Assert.Equal(HttpStatusCode.OK, (await app.Http.SendAsync(probe)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.OK, (await app.Http.GetAsync("/hello")).StatusCode);

        await app.Host.WaitForEventAsync(Ns, "requests", e => e.Str("path") == "/hello");
        var paths = (await app.Host.ReadStreamAsync(Ns, "requests")).Select(e => e.Str("path")).ToList();
        Assert.Equal(["/healthy", "/hello"], paths);
    }

    [Fact]
    public async Task AnIgnorePredicateThatThrows_DoesNotBreakTheRequest()
    {
        await using var app = await TestApp.StartAsync(o => o.Ignore = _ => throw new InvalidOperationException("bad predicate"));

        Assert.Equal(HttpStatusCode.OK, (await app.Http.GetAsync("/hello")).StatusCode);
        await app.Host.WaitForEventAsync(Ns, "requests", e => e.Str("path") == "/hello");
    }

    [Fact]
    public async Task CaptureHeaders_RecordsHeaders_ButNotSecrets()
    {
        await using var app = await TestApp.StartAsync(o => o.CaptureHeaders = true);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/hello");
        request.Headers.Add("X-Trace", "abc");
        request.Headers.Add("Authorization", "Bearer secret-token");
        request.Headers.Add("Cookie", "session=secret-cookie");
        Assert.Equal(HttpStatusCode.OK, (await app.Http.SendAsync(request)).StatusCode);

        var evt = await app.Host.WaitForEventAsync(Ns, "requests", e => e.Str("path") == "/hello");
        var headers = evt.GetProperty("requestHeaders");
        Assert.Equal("abc", Header(headers, "X-Trace"));
        Assert.Equal("(redacted)", Header(headers, "Authorization"));
        Assert.Equal("(redacted)", Header(headers, "Cookie"));
        Assert.DoesNotContain("secret", evt.GetRawText());
        Assert.Equal(JsonValueKind.Object, evt.GetProperty("responseHeaders").ValueKind);
    }

    [Fact]
    public async Task WebSockets_SaysWhenNoRegistryIsRegistered()
    {
        await using var app = await TestApp.StartAsync();

        var result = await app.Host.CallAsync(Ns, "websockets");
        Assert.False(result.GetProperty("registered").GetBoolean());
        Assert.Contains("AddWebSocketRegistry", result.Str("message"));
    }

    [Fact]
    public async Task WebSockets_ListsTrackedSockets()
    {
        await using var app = await TestApp.StartAsync(webSockets: true);

        using var client = new System.Net.WebSockets.ClientWebSocket();
        await client.ConnectAsync(new Uri($"ws://127.0.0.1:{app.Port}/ws"), CancellationToken.None);

        var deadline = DateTime.UtcNow.AddSeconds(5);
        JsonElement result;
        while (true)
        {
            result = await app.Host.CallAsync(Ns, "websockets");
            if (result.GetProperty("count").GetInt32() == 1 || DateTime.UtcNow > deadline)
                break;
            await Task.Delay(50);
        }

        Assert.True(result.GetProperty("registered").GetBoolean());
        var socket = Assert.Single(result.GetProperty("connections").EnumerateArray());
        Assert.True(socket.GetProperty("isOpen").GetBoolean());
        Assert.Equal(["kitchen"], socket.GetProperty("groups").EnumerateArray().Select(g => g.GetString()));
        Assert.Equal(1, (await app.Host.CallAsync(Ns, "status")).GetProperty("webSockets").GetInt32());
    }

    [Fact]
    public async Task Clear_EmptiesTheFeedsAndCounters()
    {
        await using var app = await TestApp.StartAsync();
        await app.Http.GetAsync("/hello");
        await app.Host.WaitForEventAsync(Ns, "requests", _ => true);

        await app.Host.CallAsync(Ns, "clear");

        Assert.Empty(await app.Host.ReadStreamAsync(Ns, "requests"));
        Assert.Empty(await app.Host.ReadStreamAsync(Ns, "lifecycle"));
        var status = await app.Host.CallAsync(Ns, "status");
        Assert.Equal(0, status.GetProperty("requestsRecorded").GetInt32());
        Assert.True(status.GetProperty("isRunning").GetBoolean());
    }

    [Fact]
    public async Task Registering_Twice_RecordsEachRequestOnce()
    {
        await using var app = await TestApp.StartAsync(registerTwice: true);

        await app.Http.GetAsync("/hello");
        await app.Http.GetAsync("/items/1");
        await app.Host.WaitForEventAsync(Ns, "requests", e => e.Str("path") == "/items/1");

        var hello = (await app.Host.ReadStreamAsync(Ns, "requests")).Count(e => e.Str("path") == "/hello");
        Assert.Equal(1, hello);
    }

    static string? Header(JsonElement headers, string name)
        => headers.EnumerateObject().SingleOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value.GetString();
}

/// <summary>A real Shiny HTTP server on a free loopback port, with the plugin and an agent over it.</summary>
sealed class TestApp : IAsyncDisposable
{
    readonly ServiceProvider? provider;

    TestApp(int port, PluginHost? host, ServiceProvider? provider)
    {
        Port = port;
        this.host = host;
        this.provider = provider;
        Http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
    }

    readonly PluginHost? host;

    public int Port { get; }
    public HttpClient Http { get; }
    public PluginHost Host => host ?? throw new InvalidOperationException("Started without the plugin.");

    public static async Task<TestApp> StartAsync(
        Action<HttpServerDevFlowOptions>? configure = null,
        bool withPlugin = true,
        bool pluginFirst = true,
        bool registerTwice = false,
        bool webSockets = false)
    {
        var port = GetFreePort();
        var services = new ServiceCollection();

        // What the app adds in a debug build, before its own server registration.
        if (withPlugin && pluginFirst)
        {
            services.AddShinyHttpServerDevFlow(configure);
            if (registerTwice)
                services.AddShinyHttpServerDevFlow(configure);
        }

        services.AddShinyHttpServer(builder => ConfigureApp(builder, port, webSockets), autoStart: false);

        if (withPlugin && !pluginFirst)
            services.AddShinyHttpServerDevFlow(configure);

        var provider = services.BuildServiceProvider();
        var server = provider.GetRequiredService<HttpServer>();
        await server.StartAsync();

        if (!withPlugin)
            return new TestApp(port, null, provider);

        // The agent disposes the provider, which stops the server.
        return new TestApp(port, PluginHost.Start(provider), null);
    }

    static void ConfigureApp(ShinyHttpServerBuilder builder, int port, bool webSockets)
    {
        builder.Options.Port = port;
        if (webSockets)
            builder.AddWebSocketRegistry();

        builder.Configure(server =>
        {
            // The app's own middleware: rejects one path, the way authentication or an IP filter would,
            // and signs a user in for another.
            server.Use(async (ctx, next) =>
            {
                if (ctx.Request.Path == "/blocked")
                {
                    ctx.Response.StatusCode = 403;
                    return;
                }
                if (ctx.Request.Path == "/me")
                    ctx.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "ada")], "test"));
                await next(ctx);
            });

            server.MapGet("/hello", ctx => ctx.Response.WriteTextAsync("hi"));
            server.MapGet("/health", ctx => ctx.Response.WriteTextAsync("ok"));
            server.MapGet("/items/{id}", ctx => ctx.Response.WriteTextAsync($"item {ctx.Request.RouteValues["id"]}"));
            server.MapPost("/me", ctx => ctx.Response.WriteTextAsync(ctx.User.Identity?.Name ?? "anonymous"));
            server.MapGet("/boom", _ => throw new InvalidOperationException("kaboom"));

            new RouteEndpointBuilder(server.MapRoute("GET", "/admin/{id}", ctx => ctx.Response.WriteTextAsync("admin")))
                .RequireAuthorization("admins")
                .RequireRateLimiting("tight")
                .DisableCors()
                .WithRequestSizeLimit(1024)
                .WithSummary("Administer an item")
                .WithTags("admin");

            if (webSockets)
            {
                server.MapGet("/ws", async ctx =>
                {
                    await using var socket = await ctx.AcceptTrackedWebSocketAsync();
                    socket.JoinGroup("kitchen");
                    while (await socket.ReceiveAsync(ctx.RequestAborted) is not null)
                    {
                    }
                });
            }
        });
    }

    public async ValueTask DisposeAsync()
    {
        Http.Dispose();
        if (host is not null)
            await host.DisposeAsync();
        if (provider is not null)
            await provider.DisposeAsync();
    }

    static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
