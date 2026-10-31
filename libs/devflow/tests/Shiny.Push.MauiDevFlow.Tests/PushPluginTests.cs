using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shiny.Push;
using Shiny.Push.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

// The plain net10.0 Shiny.Push has the interfaces but only a browser push manager, so the manager is a
// fake. The app's delegate is registered with the real AddPush<TDelegate>(), as an app does.
public class PushPluginTests
{
    const string Ns = PushDevFlowExtension.ExtensionNamespace;

    [Fact]
    public async Task Status_ReportsAccessTokensTagsAndDelegates()
    {
        await using var host = Start();

        var status = await host.CallAsync(Ns, "status");

        Assert.True(status.GetProperty("managerRegistered").GetBoolean());
        Assert.Equal(nameof(FakePushManager), status.Str("manager"));
        Assert.Equal("available", status.Str("access"));
        Assert.Equal("hub-token", status.Str("registrationToken"));
        Assert.Equal("apns-token", status.Str("nativeRegistrationToken"));
        Assert.True(status.GetProperty("tagsSupported").GetBoolean());
        Assert.Equal(["beta", "vip"], status.GetProperty("tags").EnumerateArray().Select(t => t.GetString()));
        Assert.Equal([nameof(AppPushDelegate)], status.GetProperty("appDelegates").EnumerateArray().Select(d => d.GetString()));
        Assert.Equal(0, status.GetProperty("errors").GetArrayLength());
    }

    [Fact]
    public async Task Status_WithoutTagSupport_HasNoTags()
    {
        await using var host = Start(tags: false);

        var status = await host.CallAsync(Ns, "status");

        Assert.False(status.GetProperty("tagsSupported").GetBoolean());
        Assert.Null(status.Str("tags"));
    }

    [Fact]
    public async Task SimulatePush_ReachesTheAppsDelegate_AndTheStream()
    {
        await using var host = Start();
        var app = host.Services.GetRequiredService<AppPushDelegate>();

        var result = await host.CallAsync(Ns, "simulate_push", new
        {
            title = "Order shipped",
            message = "Arriving Tuesday",
            data = new { orderId = "A-1", items = 2 }
        });

        var push = Assert.Single(app.Received);
        Assert.Equal("Order shipped", push.Notification!.Title);
        Assert.Equal("Arriving Tuesday", push.Notification.Message);
        Assert.Equal("A-1", push.Data["orderId"]);
        Assert.Equal("2", push.Data["items"]);
        Assert.Empty(app.Entries);

        Assert.Equal(0, result.GetProperty("failed").GetInt32());
        var call = Assert.Single(result.GetProperty("calls").EnumerateArray());
        Assert.Equal(nameof(AppPushDelegate), call.Str("delegate"));
        Assert.Equal("OnReceived", call.Str("method"));

        // One event: the plugin's own delegate is not called by a simulation, so nothing is doubled.
        var evt = Assert.Single(await host.ReadStreamAsync(Ns, "events"));
        Assert.Equal("received", evt.Str("kind"));
        Assert.True(evt.GetProperty("simulated").GetBoolean());
        Assert.Equal("Order shipped", evt.Str("title"));
        Assert.Contains("\"orderId\":\"A-1\"", evt.Str("data"));
        Assert.Equal([nameof(AppPushDelegate)], evt.GetProperty("delegates").EnumerateArray().Select(d => d.GetString()));
    }

    [Fact]
    public async Task SimulatePush_Tapped_CallsOnReceivedThenOnEntry()
    {
        await using var host = Start();
        var app = host.Services.GetRequiredService<AppPushDelegate>();

        await host.CallAsync(Ns, "simulate_push", new { title = "Chat", data = new { room = "7" }, tapped = true });

        Assert.Equal(["received", "entry"], app.Calls);
        Assert.Equal("7", Assert.Single(app.Entries).Data["room"]);
        var events = await host.ReadStreamAsync(Ns, "events");
        Assert.Equal(["received", "entry"], events.Select(e => e.Str("kind")));
        Assert.All(events, e => Assert.True(e.GetProperty("simulated").GetBoolean()));
    }

    [Fact]
    public async Task SimulatePush_TapOnly_SkipsOnReceived()
    {
        await using var host = Start();
        var app = host.Services.GetRequiredService<AppPushDelegate>();

        await host.CallAsync(Ns, "simulate_push", new { title = "Cold start", tapped = true, received = false });

        Assert.Equal(["entry"], app.Calls);
    }

    [Fact]
    public async Task SimulatePush_WithoutTitleOrMessage_IsADataOnlyPush()
    {
        await using var host = Start();

        await host.CallAsync(Ns, "simulate_push", new { data = new { sync = "true" } });

        var push = Assert.Single(host.Services.GetRequiredService<AppPushDelegate>().Received);
        Assert.Null(push.Notification);
        Assert.Equal("true", push.Data["sync"]);
    }

    [Fact]
    public async Task SimulatePush_ReportsADelegateThatThrows_AndStillCallsTheOthers()
    {
        await using var host = Start(extra: s => s.AddPush<FailingPushDelegate>());

        var result = await host.CallAsync(Ns, "simulate_push", new { title = "Boom" });

        Assert.Single(host.Services.GetRequiredService<AppPushDelegate>().Received);
        Assert.Equal(1, result.GetProperty("failed").GetInt32());
        var failed = Assert.Single(result.GetProperty("calls").EnumerateArray(), c => c.Str("error") is not null);
        Assert.Equal(nameof(FailingPushDelegate), failed.Str("delegate"));

        var evt = Assert.Single(await host.ReadStreamAsync(Ns, "events"));
        Assert.Equal("FailingPushDelegate: InvalidOperationException: bad payload", evt.Str("error"));
    }

    [Fact]
    public async Task SimulatePush_WithoutAppDelegates_Conflicts()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddShinyPushDevFlow();
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "simulate_push", new { title = "x" }));

        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
        Assert.Empty(await host.ReadStreamAsync(Ns, "events"));
    }

    [Fact]
    public async Task SimulateToken_CallsOnNewToken()
    {
        await using var host = Start();
        var app = host.Services.GetRequiredService<AppPushDelegate>();

        var result = await host.CallAsync(Ns, "simulate_token", new { token = "rotated" });
        var generated = await host.CallAsync(Ns, "simulate_token");

        var generatedToken = generated.Str("token");
        Assert.Equal("rotated", result.Str("token"));
        Assert.NotNull(generatedToken);
        Assert.StartsWith("devflow-", generatedToken);
        Assert.Equal(["rotated", generatedToken], app.Tokens);

        var events = await host.ReadStreamAsync(Ns, "events");
        Assert.Equal("rotated", events[0].Str("token"));
        Assert.All(events, e =>
        {
            Assert.Equal("newToken", e.Str("kind"));
            Assert.True(e.GetProperty("simulated").GetBoolean());
        });

        // A simulation only reaches the delegates; the manager keeps its token.
        Assert.Equal("hub-token", (await host.CallAsync(Ns, "status")).Str("registrationToken"));
    }

    [Fact]
    public async Task WhatShinyDelivers_IsRecorded_AsNotSimulated()
    {
        await using var host = Start();
        var push = new PushNotification(new Dictionary<string, string> { ["k"] = "v" }, new Shiny.Push.Notification("Real", "From APNs", null));

        // What the platform push manager does when a push arrives, is tapped, or the token changes.
        await host.Services.RunDelegates<IPushDelegate>(d => d.OnReceived(push), NullLogger.Instance);
        await host.Services.RunDelegates<IPushDelegate>(d => d.OnEntry(push), NullLogger.Instance);
        await host.Services.RunDelegates<IPushDelegate>(d => d.OnNewToken("fresh"), NullLogger.Instance);

        Assert.Equal(["received", "entry", "token"], host.Services.GetRequiredService<AppPushDelegate>().Calls);

        var events = await host.ReadStreamAsync(Ns, "events");
        Assert.Equal(["received", "entry", "newToken"], events.Select(e => e.Str("kind")));
        Assert.All(events, e => Assert.False(e.GetProperty("simulated").GetBoolean()));
        Assert.Equal("Real", events[0].Str("title"));
        Assert.Equal("fresh", events[2].Str("token"));
        Assert.Null(events[0].Str("delegates"));
    }

    [Fact]
    public async Task Unregister_UnregistersThroughTheManager_AndRecordsTheDelegateCall()
    {
        await using var host = Start();

        var result = await host.CallAsync(Ns, "unregister");

        Assert.Equal("hub-token", result.Str("previousToken"));
        Assert.Null(result.Str("registrationToken"));
        Assert.Equal(["hub-token"], host.Services.GetRequiredService<AppPushDelegate>().Unregistered);

        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "unregistered");
        Assert.Equal("hub-token", evt.Str("token"));
        Assert.False(evt.GetProperty("simulated").GetBoolean());
    }

    [Fact]
    public async Task CaptureDataOff_LeavesTheDataOut()
    {
        await using var host = Start(configure: o => o.CaptureData = false);

        await host.CallAsync(Ns, "simulate_push", new { title = "t", data = new { secret = "x" } });

        Assert.Null(Assert.Single(await host.ReadStreamAsync(Ns, "events")).Str("data"));
        Assert.Equal("x", Assert.Single(host.Services.GetRequiredService<AppPushDelegate>().Received).Data["secret"]);
    }

    [Fact]
    public void Registering_Twice_AddsTheDelegateOnce()
    {
        var services = new ServiceCollection().AddShinyPushDevFlow().AddShinyPushDevFlow();
        Assert.Single(services, d => d.ServiceType == typeof(IPushDelegate));
    }

    static PluginHost Start(bool tags = true, Action<PushDevFlowOptions>? configure = null, Action<IServiceCollection>? extra = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPush<AppPushDelegate>();
        services.AddSingleton<IPushManager>(sp => new FakePushManager(sp, tags ? new FakeTags("beta", "vip") : null));
        extra?.Invoke(services);

        // What the app adds in a debug build. The agent finds the plugin in the services.
        services.AddShinyPushDevFlow(configure);

        return PluginHost.Start(services.BuildServiceProvider());
    }
}

public class AppPushDelegate : PushDelegate
{
    readonly object gate = new();

    public List<string> Calls { get; } = [];
    public List<PushNotification> Received { get; } = [];
    public List<PushNotification> Entries { get; } = [];
    public List<string> Tokens { get; } = [];
    public List<string> Unregistered { get; } = [];

    public override Task OnReceived(PushNotification notification) => Add("received", Received, notification);
    public override Task OnEntry(PushNotification notification) => Add("entry", Entries, notification);
    public override Task OnNewToken(string token) => Add("token", Tokens, token);
    public override Task OnUnRegistered(string token) => Add("unregistered", Unregistered, token);

    Task Add<T>(string call, List<T> list, T value)
    {
        lock (gate)
        {
            Calls.Add(call);
            list.Add(value);
        }
        return Task.CompletedTask;
    }
}

public class FailingPushDelegate : PushDelegate
{
    public override Task OnReceived(PushNotification notification) => throw new InvalidOperationException("bad payload");
}

/// <summary>Behaves like a platform manager: unregistering calls OnUnRegistered on every delegate.</summary>
public class FakePushManager(IServiceProvider services, IPushTagSupport? tags) : IPushManager
{
    public IPushTagSupport? Tags => tags;
    public string? RegistrationToken { get; private set; } = "hub-token";
    public string? NativeRegistrationToken { get; private set; } = "apns-token";

    public Task<AccessState> GetCurrentAccess() => Task.FromResult(AccessState.Available);

    public Task<PushAccessState> RequestAccess(CancellationToken cancelToken = default)
        => Task.FromResult(new PushAccessState(AccessState.Available, RegistrationToken));

    public async Task UnRegister()
    {
        var token = RegistrationToken!;
        RegistrationToken = null;
        NativeRegistrationToken = null;
        await services.RunDelegates<IPushDelegate>(d => d.OnUnRegistered(token), NullLogger.Instance);
    }
}

public class FakeTags(params string[] tags) : IPushTagSupport
{
    public string[]? RegisteredTags { get; private set; } = tags;
    public Task SetTags(params string[]? tags) { RegisteredTags = tags; return Task.CompletedTask; }
    public Task AddTag(string tag) { RegisteredTags = [.. RegisteredTags ?? [], tag]; return Task.CompletedTask; }
    public Task RemoveTag(string tag) { RegisteredTags = RegisteredTags?.Where(t => t != tag).ToArray(); return Task.CompletedTask; }
    public Task ClearTags() { RegisteredTags = null; return Task.CompletedTask; }
}
