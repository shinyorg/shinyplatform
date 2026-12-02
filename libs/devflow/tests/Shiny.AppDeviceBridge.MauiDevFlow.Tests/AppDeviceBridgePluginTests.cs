using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shiny.AppDeviceBridge;
using Shiny.AppDeviceBridge.MauiDevFlow;
using Shiny.AppDeviceBridge.WebView;
using Shiny.Net.HttpServer;
using Shiny.Net.HttpServer.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

public class AppDeviceBridgePluginTests
{
    const string Ns = AppDeviceBridgeDevFlowExtension.ExtensionNamespace;

    [Fact]
    public async Task BridgeCalls_AreRecorded_WithBridgeEndpointAndOrigin()
    {
        await using var app = await BridgeTestApp.StartAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await app.Http.GetAsync("/_bridge/echo/ping?token=secret&x=1")).StatusCode);

        var evt = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/ping");
        Assert.Equal("bridge", evt.Str("kind"));
        Assert.Equal("echo", evt.Str("bridge"));
        Assert.Equal("/_bridge/echo/ping", evt.Str("endpoint"));
        Assert.Equal("GET", evt.Str("method"));
        Assert.Equal(204, evt.GetProperty("statusCode").GetInt32());
        Assert.Equal("ok", evt.Str("outcome"));
        Assert.Equal("Device", evt.Str("origin"));
        Assert.StartsWith("127.0.0.1:", evt.Str("remoteAddress"));
        Assert.Null(evt.Str("errorCode"));

        // The launch token is never recorded.
        Assert.Equal("?token=(redacted)&x=1", evt.Str("query"));
        Assert.DoesNotContain("secret", evt.GetRawText());
    }

    [Fact]
    public async Task Bodies_AndSizes_AreRecorded()
    {
        await using var app = await BridgeTestApp.StartAsync();

        var response = await app.Http.PostAsJsonAsync("/_bridge/echo/say", new { text = "hello" });
        Assert.Equal("""{"text":"HELLO"}""", await response.Content.ReadAsStringAsync());

        var evt = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/say");
        Assert.Equal("POST", evt.Str("method"));
        Assert.Equal("/_bridge/echo/say", evt.Str("endpoint"));
        Assert.Equal("""{"text":"hello"}""", evt.Str("requestBody"));
        Assert.Equal("""{"text":"HELLO"}""", evt.Str("responseBody"));
        Assert.Equal(16, evt.GetProperty("requestBytes").GetInt64());
        Assert.Equal(16, evt.GetProperty("responseBytes").GetInt64());
        Assert.StartsWith("application/json", evt.Str("requestContentType"));
        Assert.StartsWith("application/json", evt.Str("responseContentType"));
    }

    [Fact]
    public async Task LongAndBinaryBodies_AreCutOrLeftOut()
    {
        await using var app = await BridgeTestApp.StartAsync(o => o.MaxBodyLength = 8);

        await app.Http.PostAsJsonAsync("/_bridge/echo/say", new { text = "a long message" });
        await app.Http.GetAsync("/_bridge/echo/photo");

        var say = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/say");
        Assert.Equal("""{"text":…""", say.Str("requestBody"));

        var photo = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/photo");
        Assert.Equal("(binary)", photo.Str("responseBody"));
        Assert.Equal(8, photo.GetProperty("responseBytes").GetInt64());
        Assert.Equal("image/png", photo.Str("responseContentType"));
    }

    [Fact]
    public async Task CaptureBodiesOff_KeepsSizesButNoText()
    {
        await using var app = await BridgeTestApp.StartAsync(o => o.CaptureBodies = false);

        await app.Http.PostAsJsonAsync("/_bridge/echo/say", new { text = "private" });

        var evt = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/say");
        Assert.Null(evt.Str("requestBody"));
        Assert.Null(evt.Str("responseBody"));
        Assert.Equal(18, evt.GetProperty("requestBytes").GetInt64());
        Assert.DoesNotContain("private", evt.GetRawText());

        var detail = await app.Host.CallAsync(Ns, "traffic", new { id = evt.Str("id") });
        Assert.Null(detail.Str("requestBody"));
    }

    [Fact]
    public async Task FailuresAndUnsupportedServices_HaveTheirOutcomeAndBridgeErrorCode()
    {
        await using var app = await BridgeTestApp.StartAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, (await app.Http.GetAsync("/_bridge/echo/boom")).StatusCode);
        Assert.Equal(HttpStatusCode.NotImplemented, (await app.Http.GetAsync("/_bridge/echo/missing")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Http.PostAsync("/_bridge/echo/say", new StringContent("nope"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await app.Http.GetAsync("/_bridge/echo/nothing-here")).StatusCode);

        var boom = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/boom");
        Assert.Equal(500, boom.GetProperty("statusCode").GetInt32());
        Assert.Equal("error", boom.Str("outcome"));
        Assert.Equal("bridge_failed", boom.Str("errorCode"));

        var missing = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/missing");
        Assert.Equal("not_supported", missing.Str("outcome"));
        Assert.Equal("not_supported", missing.Str("errorCode"));

        var bad = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/say");
        Assert.Equal("rejected", bad.Str("outcome"));
        Assert.Equal("bad_request", bad.Str("errorCode"));

        var unknown = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/nothing-here");
        Assert.Equal("rejected", unknown.Str("outcome"));
        Assert.Null(unknown.Str("endpoint"));
        Assert.Equal("echo", unknown.Str("bridge"));

        var status = await app.Host.CallAsync(Ns, "status");
        Assert.Equal(4, status.GetProperty("traffic").GetProperty("recorded").GetInt32());
        Assert.Equal(1, status.GetProperty("traffic").GetProperty("failed").GetInt32());
    }

    [Fact]
    public async Task CallsBeforeTheAgentStarted_AreInTheStream()
    {
        await using var app = await BridgeTestApp.StartAsync(startAgent: false);

        await app.Http.GetAsync("/_bridge/echo/ping");
        await app.Services.GetRequiredService<TrafficRecorder>().WaitForAsync(x => x.Path == "/_bridge/echo/ping");

        app.StartAgent();

        var events = await app.Host.ReadStreamAsync(Ns, "traffic");
        Assert.Single(events, e => e.Str("path") == "/_bridge/echo/ping");
    }

    [Fact]
    public async Task OnlyTheBridgeServersPaths_AreRecordedByDefault()
    {
        await using var app = await BridgeTestApp.StartAsync();

        Assert.Equal("[]", await app.Http.GetStringAsync("/api/orders"));
        await app.Http.GetAsync("/_bridge/host");
        await app.Http.GetAsync("/_bridge/echo/ping");

        await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/ping");
        var events = await app.Host.ReadStreamAsync(Ns, "traffic");
        Assert.DoesNotContain(events, e => e.Str("path") == "/api/orders");
        Assert.Equal("host", Assert.Single(events, e => e.Str("path") == "/_bridge/host").Str("kind"));

        // The traffic tool can still show everything when asked.
        var all = await app.Host.CallAsync(Ns, "traffic", new { all = true, kind = "app" });
        var order = Assert.Single(all.GetProperty("requests").EnumerateArray());
        Assert.Equal("/api/orders", order.Str("endpoint"));
    }

    [Fact]
    public async Task IncludeAllTraffic_RecordsTheAppsOwnEndpoints()
    {
        await using var app = await BridgeTestApp.StartAsync(o => o.IncludeAllTraffic = true);

        await app.Http.GetStringAsync("/api/orders");

        var evt = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/api/orders");
        Assert.Equal("app", evt.Str("kind"));
        Assert.Equal("/api/orders", evt.Str("endpoint"));
        Assert.Null(evt.Str("bridge"));
    }

    [Fact]
    public async Task Traffic_FiltersAndShowsOneExchangeInFull()
    {
        await using var app = await BridgeTestApp.StartAsync();

        await app.Http.GetAsync("/_bridge/echo/ping");
        await app.Http.GetAsync("/_bridge/sensor/read");
        using (var request = new HttpRequestMessage(HttpMethod.Post, "/_bridge/echo/say"))
        {
            request.Headers.Add("Authorization", "Bearer secret-token");
            request.Headers.Add("X-Trace", "abc");
            request.Content = JsonContent.Create(new { text = "hi" });
            await app.Http.SendAsync(request);
        }
        await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/say");

        var echo = await app.Host.CallAsync(Ns, "traffic", new { bridge = "echo" });
        Assert.Equal(
            ["/_bridge/echo/say", "/_bridge/echo/ping"],
            echo.GetProperty("requests").EnumerateArray().Select(r => r.Str("target")));

        var failed = await app.Host.CallAsync(Ns, "traffic", new { failed = true });
        var sensor = Assert.Single(failed.GetProperty("requests").EnumerateArray());
        Assert.Equal("sensor", sensor.Str("bridge"));
        Assert.Equal("not_supported", sensor.Str("outcome"));

        var limited = await app.Host.CallAsync(Ns, "traffic", new { limit = 1 });
        Assert.Single(limited.GetProperty("requests").EnumerateArray());

        var say = echo.GetProperty("requests")[0];
        var detail = await app.Host.CallAsync(Ns, "traffic", new { id = say.Str("id") });
        Assert.Equal("/_bridge/echo/say", detail.GetProperty("request").Str("target"));
        Assert.Equal("abc", Header(detail.GetProperty("requestHeaders"), "X-Trace"));
        Assert.Equal("(redacted)", Header(detail.GetProperty("requestHeaders"), "Authorization"));
        Assert.DoesNotContain("secret", detail.GetRawText());
        Assert.Equal("""{"text":"hi"}""", detail.Str("requestBody"));
        Assert.Equal("""{"text":"HI"}""", detail.Str("responseBody"));
        Assert.Equal("Captured", detail.Str("responseBodyState"));

        var missing = await Assert.ThrowsAsync<HttpRequestException>(() => app.Host.CallAsync(Ns, "traffic", new { id = "nope" }));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Status_DescribesTheBridgeServer()
    {
        await using var app = await BridgeTestApp.StartAsync(o => o.AddEvent("echo.said", TestJson.Default.EchoMessage).AddEvent("page.refresh"));

        var status = await app.Host.CallAsync(Ns, "status");
        Assert.True(status.GetProperty("registered").GetBoolean());
        Assert.True(status.GetProperty("isRunning").GetBoolean());
        Assert.Equal(app.Origin.ToString(), status.Str("origin"));
        Assert.Equal("devflow-test", status.Str("appId"));
        Assert.True(status.GetProperty("isDebug").GetBoolean());
        Assert.Equal("/_bridge", status.GetProperty("paths").Str("bridge"));
        Assert.Equal(["sensor"], status.GetProperty("unsupported").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(0, status.GetProperty("eventStreams").GetInt32());
        Assert.Empty(status.GetProperty("tunnels").EnumerateArray());
        Assert.Null(status.Str("webApp"));
        Assert.True(status.GetProperty("traffic").GetProperty("recording").GetBoolean());
        Assert.Equal(300, status.GetProperty("traffic").GetProperty("maxExchanges").GetInt32());
        Assert.Null(status.Str("warning"));

        var events = status.GetProperty("fireableEvents").EnumerateArray().ToDictionary(e => e.Str("name")!, e => e.Str("payloadType"));
        Assert.Equal("EchoMessage", events["echo.said"]);
        Assert.Equal("json", events["page.refresh"]);

        var bridgeCount = status.GetProperty("bridges").GetInt32();
        Assert.Equal(app.BridgeServer.Bridges.Count, bridgeCount);
    }

    [Fact]
    public async Task Status_WarnsWhenTheTrafficRecorderIsOff()
    {
        await using var app = await BridgeTestApp.StartAsync();

        app.Services.GetRequiredService<TrafficRecorder>().IsRecording = false;
        await app.Http.GetAsync("/_bridge/echo/ping");

        var status = await app.Host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("traffic").GetProperty("recording").GetBoolean());
        Assert.Contains("switched off", status.Str("warning"));
        Assert.Empty(await app.Host.ReadStreamAsync(Ns, "traffic"));
    }

    [Fact]
    public async Task Bridges_ListsEndpointsAndTotals()
    {
        await using var app = await BridgeTestApp.StartAsync();

        await app.Http.GetAsync("/_bridge/echo/ping");
        await app.Http.GetAsync("/_bridge/echo/boom");
        await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/boom");

        var bridges = await app.Host.CallAsync(Ns, "bridges");
        var names = bridges.EnumerateArray().Select(b => b.Str("name")).ToList();
        Assert.Contains("echo", names);
        Assert.Contains("sensor", names);

        var echo = Assert.Single(bridges.EnumerateArray(), b => b.Str("name") == "echo");
        Assert.True(echo.GetProperty("isSupported").GetBoolean());
        Assert.Equal("EchoBridge", echo.Str("type"));
        Assert.Equal("/_bridge/echo", echo.Str("prefix"));
        var endpoints = echo.GetProperty("endpoints").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains("GET /_bridge/echo/ping", endpoints);
        Assert.Contains("POST /_bridge/echo/say", endpoints);
        Assert.Equal(5, endpoints.Count);
        Assert.Equal(2, echo.GetProperty("calls").GetInt64());
        Assert.Equal(1, echo.GetProperty("failed").GetInt64());

        var sensor = await app.Host.CallAsync(Ns, "bridges", new { name = "sens" });
        var only = Assert.Single(sensor.EnumerateArray());
        Assert.False(only.GetProperty("isSupported").GetBoolean());
        Assert.Equal(["GET /_bridge/sensor/read"], only.GetProperty("endpoints").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task FireEvent_ReachesThePagesEventStream()
    {
        await using var app = await BridgeTestApp.StartAsync(o => o.AddEvent("echo.said", TestJson.Default.EchoMessage));

        // Nobody listening: sent, but nothing delivered.
        var unheard = await app.Host.CallAsync(Ns, "fire_event", new { name = "echo.said", payload = new { text = "early" } });
        Assert.Equal(0, unheard.GetProperty("listeners").GetInt32());
        Assert.False(unheard.GetProperty("delivered").GetBoolean());

        await using var page = await PageEventStream.OpenAsync(app.Http, "echo.said");
        await WaitUntilAsync(async () => (await app.Host.CallAsync(Ns, "status")).GetProperty("eventStreams").GetInt32() == 1);

        // The page's stream subscribes to the topic shortly after it opens.
        JsonElement result = default;
        await WaitUntilAsync(async () =>
        {
            result = await app.Host.CallAsync(Ns, "fire_event", new { name = "echo.said", payload = new { text = "from devflow" } });
            return result.GetProperty("listeners").GetInt32() == 1;
        });
        Assert.True(result.GetProperty("delivered").GetBoolean());

        Assert.Equal("""{"text":"from devflow"}""", await page.ReadEventAsync("echo.said"));
    }

    [Fact]
    public async Task FireEvent_SendsRawJsonEvents()
    {
        await using var app = await BridgeTestApp.StartAsync(o => o.AddEvent("page.refresh"));

        await using var page = await PageEventStream.OpenAsync(app.Http, "page.refresh");
        await WaitUntilAsync(async () =>
        {
            var result = await app.Host.CallAsync(Ns, "fire_event", new { name = "page.refresh", payload = new { reason = "test", count = 2 } });
            return result.GetProperty("listeners").GetInt32() == 1;
        });

        using var data = JsonDocument.Parse(await page.ReadEventAsync("page.refresh"));
        Assert.Equal("test", data.RootElement.GetProperty("reason").GetString());
        Assert.Equal(2, data.RootElement.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task FireEvent_RefusesEventsItCannotFire()
    {
        await using var app = await BridgeTestApp.StartAsync(o => o
            .AddEvent("echo.tick", TestJson.Default.EchoMessage)          // mapped to a native source by the bridge
            .AddEvent("echo.said"));                                      // published by the bridge as EchoMessage, not raw JSON

        var unregistered = await Assert.ThrowsAsync<HttpRequestException>(() => app.Host.CallAsync(Ns, "fire_event", new { name = "gps.reading", payload = new { } }));
        Assert.Equal(HttpStatusCode.NotFound, unregistered.StatusCode);

        var native = await Assert.ThrowsAsync<HttpRequestException>(() => app.Host.CallAsync(Ns, "fire_event", new { name = "echo.tick", payload = new { text = "x" } }));
        Assert.Equal(HttpStatusCode.Conflict, native.StatusCode);

        var otherType = await Assert.ThrowsAsync<HttpRequestException>(() => app.Host.CallAsync(Ns, "fire_event", new { name = "echo.said", payload = new { text = "x" } }));
        Assert.Equal(HttpStatusCode.Conflict, otherType.StatusCode);

        var missingName = await Assert.ThrowsAsync<HttpRequestException>(() => app.Host.CallAsync(Ns, "fire_event", new { payload = new { } }));
        Assert.Equal(HttpStatusCode.BadRequest, missingName.StatusCode);
    }

    [Fact]
    public async Task FireEvent_RejectsAPayloadOfTheWrongShape()
    {
        await using var app = await BridgeTestApp.StartAsync(o => o.AddEvent("echo.said", TestJson.Default.EchoMessage));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => app.Host.CallAsync(Ns, "fire_event", new { name = "echo.said", payload = new[] { 1, 2 } }));
        Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
    }

    [Fact]
    public async Task TheEventStream_IsRecordedWhenItCloses()
    {
        await using var app = await BridgeTestApp.StartAsync();

        await using (var page = await PageEventStream.OpenAsync(app.Http, "echo.said"))
        {
            await page.ReadEventAsync("bridge.stream");
        }

        var evt = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/events");
        Assert.Equal("events", evt.Str("kind"));
        Assert.Null(evt.Str("bridge"));
        Assert.Equal("?topics=echo.said", evt.Str("query"));
    }

    [Fact]
    public async Task Clear_EmptiesTheFeedsTotalsAndTrafficTool()
    {
        await using var app = await BridgeTestApp.StartAsync();
        await app.Http.GetAsync("/_bridge/echo/ping");
        await app.Host.WaitForEventAsync(Ns, "traffic", _ => true);

        await app.Host.CallAsync(Ns, "clear");

        Assert.Empty(await app.Host.ReadStreamAsync(Ns, "traffic"));
        Assert.Empty((await app.Host.CallAsync(Ns, "traffic")).GetProperty("requests").EnumerateArray());
        var status = await app.Host.CallAsync(Ns, "status");
        Assert.Equal(0, status.GetProperty("traffic").GetProperty("recorded").GetInt32());
        Assert.Equal(0, status.GetProperty("traffic").GetProperty("held").GetInt32());
        var echo = Assert.Single((await app.Host.CallAsync(Ns, "bridges", new { name = "echo" })).EnumerateArray());
        Assert.Equal(0, echo.GetProperty("calls").GetInt64());

        // The app's own recorder keeps its window; the server keeps serving and recording.
        Assert.NotEmpty(app.Services.GetRequiredService<TrafficRecorder>().Snapshot());
        await app.Http.GetAsync("/_bridge/echo/missing");
        await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/missing");
        Assert.Equal(
            ["/_bridge/echo/missing"],
            (await app.Host.CallAsync(Ns, "traffic")).GetProperty("requests").EnumerateArray().Select(r => r.Str("target")));
    }

    [Fact]
    public async Task Registering_Twice_RecordsEachCallOnce()
    {
        await using var app = await BridgeTestApp.StartAsync(registerTwice: true);

        await app.Http.GetAsync("/_bridge/echo/ping");
        await app.Http.GetAsync("/_bridge/echo/missing");
        await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/missing");

        var events = await app.Host.ReadStreamAsync(Ns, "traffic");
        Assert.Single(events, e => e.Str("path") == "/_bridge/echo/ping");
    }

    [Fact]
    public async Task RegisteredAfterTheBridgeServer_RecordsTheSame()
    {
        await using var app = await BridgeTestApp.StartAsync(pluginFirst: false);

        await app.Http.GetAsync("/_bridge/echo/ping");

        var evt = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/ping");
        Assert.Equal("ok", evt.Str("outcome"));
    }

    [Fact]
    public void Registering_DoesNotRegisterTheBridgeServer()
    {
        // MAUI's UseAppDeviceBridge does its one-time host setup only when no bridge server is registered yet, so the plugin
        // registered first must not register one.
        var services = new ServiceCollection();
        services.AddShinyAppDeviceBridgeDevFlow();

        Assert.DoesNotContain(services, d => d.ServiceType == typeof(AppDeviceBridgeServer));
        Assert.Contains(services, d => d.ServiceType == typeof(TrafficRecorder));
    }

    [Fact]
    public async Task TheAppsTrafficRecorderOptions_AreShared()
    {
        var services = new ServiceCollection();
        services.AddShinyAppDeviceBridgeDevFlow(o => o.ConfigureTraffic = t => t.MaxExchanges = 50);
        services.AddShinyHttpServer(http => http.AddTrafficRecorder(t => t.MaxBodyBytes = 1024), autoStart: false);
        await using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<TrafficRecorder>().Options;
        Assert.Equal(50, options.MaxExchanges);
        Assert.Equal(1024, options.MaxBodyBytes);
        Assert.Single(services, d => d.ServiceType == typeof(TrafficRecorder));
    }

    [Fact]
    public async Task WithoutABridgeServer_StatusSaysSo()
    {
        var services = new ServiceCollection();
        services.AddShinyAppDeviceBridgeDevFlow();
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        var status = await host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("registered").GetBoolean());
        Assert.Contains("UseAppDeviceBridge", status.Str("warning"));
        Assert.Empty((await host.CallAsync(Ns, "bridges")).EnumerateArray());
    }

    [Fact]
    public async Task CoexistsWithTheHttpServerPlugin_EachSeesTheBridgeCall()
    {
        await using var app = await BridgeTestApp.StartAsync(withHttpServerPlugin: true);

        await app.Http.GetAsync("/_bridge/echo/ping");

        var bridge = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/ping");
        var http = await app.Host.WaitForEventAsync(HttpServerDevFlowExtension.ExtensionNamespace, "requests", e => e.Str("path") == "/_bridge/echo/ping");
        Assert.Equal("echo", bridge.Str("bridge"));
        Assert.Equal(204, http.GetProperty("statusCode").GetInt32());
        Assert.Equal("/_bridge/echo/ping", http.Str("route"));

        Assert.Single(await app.Host.ReadStreamAsync(Ns, "traffic"), e => e.Str("path") == "/_bridge/echo/ping");
        Assert.Single(await app.Host.ReadStreamAsync(HttpServerDevFlowExtension.ExtensionNamespace, "requests"), e => e.Str("path") == "/_bridge/echo/ping");
    }

    [Fact]
    public async Task WebApp_HostStatusAndVersion_AreReported()
    {
        await using var app = await BridgeTestApp.StartAsync(webApp: true);

        var events = await app.Host.ReadStreamAsync(Ns, "host");
        Assert.Equal(["Starting", "Ready"], events.Select(e => e.Str("state")));
        Assert.All(events, e => Assert.Equal("status", e.Str("kind")));
        Assert.Equal("1.0.0", events[^1].Str("version"));
        Assert.Equal("Baseline", events[^1].Str("packageOrigin"));

        var status = await app.Host.CallAsync(Ns, "status");
        var webApp = status.GetProperty("webApp");
        Assert.Equal("Ready", webApp.Str("state"));
        Assert.Equal("1.0.0", webApp.Str("version"));
        Assert.Equal("Baseline", webApp.Str("packageOrigin"));
        Assert.Null(webApp.Str("pendingVersion"));
        Assert.Null(webApp.Str("lastCheck"));
        Assert.Contains("WebAppHost", status.GetProperty("extensions").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task WebApp_CallsFromTheWebViewSucceed_AndOthersAreRecordedAsRefused()
    {
        await using var app = await BridgeTestApp.StartAsync(webApp: true, isDebug: false);

        // The WebView, holding the launch session.
        Assert.Equal(HttpStatusCode.NoContent, (await app.Http.GetAsync("/_bridge/echo/ping")).StatusCode);

        // Another app on the device: no session.
        using (var stranger = new HttpClient { BaseAddress = app.Origin })
            Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/_bridge/echo/boom")).StatusCode);

        var ok = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/ping");
        Assert.Equal("ok", ok.Str("outcome"));

        var refused = await app.Host.WaitForEventAsync(Ns, "traffic", e => e.Str("path") == "/_bridge/echo/boom");
        Assert.Equal(401, refused.GetProperty("statusCode").GetInt32());
        Assert.Equal("refused", refused.Str("outcome"));

        // The launch exchange and the page's files are not the bridges' traffic.
        var events = await app.Host.ReadStreamAsync(Ns, "traffic");
        Assert.DoesNotContain(events, e => e.Str("kind") == "webapp");
        Assert.Contains(events, e => e.Str("kind") == "host" && e.Str("path")!.StartsWith("/_host/start"));

        var files = await app.Host.CallAsync(Ns, "traffic", new { all = true, kind = "webapp" });
        Assert.Contains(files.GetProperty("requests").EnumerateArray(), r => r.Str("target") == "/");
    }

    static string? Header(JsonElement headers, string name)
        => headers.EnumerateObject().SingleOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Value.GetString();

    static async Task WaitUntilAsync(Func<Task<bool>> condition, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!await condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new Xunit.Sdk.XunitException("The condition was not met in time.");
            await Task.Delay(50);
        }
    }
}
