using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shiny.Data.Sync;
using Shiny.Data.Sync.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

// The plain net10.0 Shiny.Data.Sync ships the real HttpClient sync engine (manager, outbox loop, inbox
// processor, REST transport), so these tests sync through Shiny's own code against an in-process server
// (SyncTestHost), with the app's delegate registered by AddDataSync as an app does.
public class DataSyncPluginTests
{
    const string Ns = DataSyncDevFlowExtension.ExtensionNamespace;

    static readonly string NoteKey = typeof(Note).FullName!;
    static readonly string TagKey = typeof(Tag).FullName!;
    static readonly string PhotoKey = typeof(Photo).FullName!;

    [Fact]
    public async Task Status_ReportsTheManagerEndpointsAndDelegates()
    {
        await using var host = await SyncTestHost.StartAsync();

        var status = await host.Plugin.CallAsync(Ns, "status");

        Assert.True(status.GetProperty("managerRegistered").GetBoolean());
        Assert.Equal("HttpClientDataSyncManager", status.Str("manager"));
        Assert.True(status.GetProperty("monitoring").GetBoolean());
        Assert.Equal(0, status.GetProperty("pending").GetInt32());
        Assert.Equal([nameof(AppSyncDelegate)], status.GetProperty("appDelegates").EnumerateArray().Select(d => d.GetString()));
        Assert.Equal(0, status.GetProperty("errors").GetArrayLength());

        var endpoints = status.GetProperty("endpoints").EnumerateArray().ToDictionary(e => e.Str("name")!);
        Assert.Equal(["Note", "Photo", "Tag"], endpoints.Keys.Order());
        Assert.Equal($"{SyncTestHost.Base}/notes", endpoints["Note"].Str("url"));
        Assert.Equal(2, endpoints["Note"].GetProperty("maxAttempts").GetInt32());
        Assert.Equal("askDelegate", endpoints["Note"].Str("conflictPolicy"));
        Assert.Equal("serverWins", endpoints["Photo"].Str("conflictPolicy"));
        Assert.Equal("pullOnly", endpoints["Tag"].Str("direction"));
        Assert.Null(endpoints["Tag"].Str("minPullInterval"));
        Assert.Null(endpoints["Note"].Str("lastPulledAt"));
    }

    [Fact]
    public async Task SentOperation_IsInTheFeedFromQueuedToSent()
    {
        await using var host = await SyncTestHost.StartAsync();

        var op = await host.Manager.Queue(SyncVerb.Create, new Note("n-ok", "hello"));

        var sent = await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "outboxSent");
        Assert.Equal(op.Identifier, sent.Str("operationId"));
        Assert.Equal("Note", sent.Str("endpoint"));
        Assert.Equal(NoteKey, sent.Str("endpointKey"));
        Assert.Equal("n-ok", sent.Str("entityId"));
        Assert.Equal("create", sent.Str("verb"));
        Assert.Equal(201, sent.GetProperty("statusCode").GetInt32());
        Assert.Contains("hello", sent.Str("payload"));

        var kinds = (await host.Plugin.ReadStreamAsync(Ns, "events")).Select(e => e.Str("kind"));
        Assert.Equal(["outboxQueued", "outboxStarted", "outboxSent"], kinds);
        Assert.Contains("n-ok", host.AppDelegate.Sent);
        Assert.Equal(1, (await host.Plugin.CallAsync(Ns, "status")).GetProperty("totals").GetProperty("sent").GetInt32());
    }

    [Fact]
    public async Task RejectedOperation_FailsWithItsStatusCode()
    {
        await using var host = await SyncTestHost.StartAsync();

        await host.Manager.Queue(SyncVerb.Create, new Note("n-bad", "reject"));

        var failed = await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "outboxFailed");
        Assert.Equal("n-bad", failed.Str("entityId"));
        Assert.Equal(400, failed.GetProperty("statusCode").GetInt32());
        Assert.Contains("text is not allowed", failed.Str("error"));
        Assert.Contains(("n-bad", 400), host.AppDelegate.Errors);

        var totals = (await host.Plugin.CallAsync(Ns, "status")).GetProperty("totals");
        Assert.Equal(1, totals.GetProperty("failed").GetInt32());
        Assert.StartsWith("Note Create n-bad: HTTP 400 HttpRequestException", totals.Str("lastError"));
    }

    [Fact]
    public async Task TransientFailure_SchedulesARetry_AndPendingShowsIt()
    {
        await using var host = await SyncTestHost.StartAsync();

        var op = await host.Manager.Queue(SyncVerb.Update, new Note("n-flaky", "flaky"));

        var retry = await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "outboxRetryScheduled");
        Assert.Equal(503, retry.GetProperty("statusCode").GetInt32());
        Assert.NotNull(retry.Str("nextAttemptAt"));
        Assert.NotNull(retry.Str("error"));
        Assert.Null(retry.Str("resolution"));

        var pending = Assert.Single((await host.Plugin.CallAsync(Ns, "pending")).EnumerateArray());
        Assert.Equal(op.Identifier, pending.Str("id"));
        Assert.Equal("update", pending.Str("verb"));
        Assert.Equal("pending", pending.Str("state"));
        Assert.Equal(1, pending.GetProperty("attempts").GetInt32());
        Assert.Contains("503", pending.Str("lastError"));
        Assert.NotNull(pending.Str("nextAttemptAt"));
        Assert.Contains("flaky", pending.Str("payload"));

        Assert.Equal(1, (await host.Plugin.CallAsync(Ns, "status")).GetProperty("totals").GetProperty("retriesScheduled").GetInt32());
    }

    [Fact]
    public async Task Conflict_IsRecorded_WithHowItWasResolved()
    {
        await using var host = await SyncTestHost.StartAsync();

        await host.Manager.Queue(SyncVerb.Update, new Note("n-c", "conflict"));

        var conflict = await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "outboxConflict");
        Assert.Equal(409, conflict.GetProperty("statusCode").GetInt32());
        var resolved = await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "outboxSent");
        Assert.StartsWith("acceptRemote", resolved.Str("resolution"));
        Assert.Contains("n-c", host.AppDelegate.Conflicts);

        var totals = (await host.Plugin.CallAsync(Ns, "status")).GetProperty("totals");
        Assert.Equal(1, totals.GetProperty("conflicts").GetInt32());
        Assert.Equal(0, totals.GetProperty("sent").GetInt32());
    }

    [Fact]
    public async Task PullAll_PullsWhatShinyPulls_AndSaysWhatItSkipped()
    {
        await using var host = await SyncTestHost.StartAsync();

        var result = await host.Plugin.CallAsync(Ns, "pull_all");

        Assert.Equal("PullAll", result.Str("call"));
        var pulled = result.GetProperty("pulled").EnumerateArray().ToDictionary(p => p.Str("endpointKey")!);
        Assert.True(pulled[NoteKey].GetProperty("succeeded").GetBoolean());
        Assert.Equal(2, pulled[NoteKey].GetProperty("itemCount").GetInt32());
        Assert.Equal("c1", pulled[NoteKey].Str("cursor"));
        Assert.False(pulled[PhotoKey].GetProperty("succeeded").GetBoolean());
        Assert.Contains("500", pulled[PhotoKey].Str("error"));

        var skipped = Assert.Single(result.GetProperty("skipped").EnumerateArray());
        Assert.Equal(TagKey, skipped.Str("endpointKey"));
        Assert.Contains("manual only", skipped.Str("reason"));

        // The app's delegate got the items; the feed has each one.
        Assert.Equal(2, host.AppDelegate.Received.Count(r => r.Endpoint == NoteKey));
        var items = (await host.Plugin.ReadStreamAsync(Ns, "events")).Where(e => e.Str("kind") == "inboxItemReceived").ToList();
        Assert.Equal(["create", "delete"], items.Select(i => i.Str("verb")));
        Assert.Contains("from server", items[0].Str("payload"));

        var status = await host.Plugin.CallAsync(Ns, "status");
        var note = status.GetProperty("endpoints").EnumerateArray().Single(e => e.Str("name") == "Note");
        Assert.Equal("c1", note.Str("cursor"));
        Assert.NotNull(note.Str("lastPulledAt"));
        Assert.Equal(2, note.GetProperty("lastPull").GetProperty("itemCount").GetInt32());
        var totals = status.GetProperty("totals");
        Assert.Equal(1, totals.GetProperty("pulls").GetInt32());
        Assert.Equal(1, totals.GetProperty("pullFailures").GetInt32());
        Assert.Equal(2, totals.GetProperty("itemsReceived").GetInt32());
        Assert.StartsWith("pull Photo:", totals.Str("lastError"));
    }

    [Fact]
    public async Task PullAll_WithAnEndpoint_PullsAManualOnlyEndpoint()
    {
        await using var host = await SyncTestHost.StartAsync();

        var result = await host.Plugin.CallAsync(Ns, "pull_all", new { endpoint = "tag" });

        Assert.Equal("PullNow", result.Str("call"));
        var pulled = Assert.Single(result.GetProperty("pulled").EnumerateArray());
        Assert.Equal(TagKey, pulled.Str("endpointKey"));
        Assert.Equal("t1", pulled.Str("cursor"));
        Assert.Empty(result.GetProperty("skipped").EnumerateArray());
        Assert.Contains(host.AppDelegate.Received, r => r.Endpoint == TagKey && r.Verb == SyncVerb.Update);
    }

    [Fact]
    public async Task PullAll_WithAnUnknownEndpoint_IsNotFound()
    {
        await using var host = await SyncTestHost.StartAsync();

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.Plugin.CallAsync(Ns, "pull_all", new { endpoint = "Nope" }));

        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
    }

    [Fact]
    public async Task Cancel_RemovesAnOperationBeingSent()
    {
        await using var host = await SyncTestHost.StartAsync();
        var op = await host.Manager.Queue(SyncVerb.Create, new Note("n-hold", "hold"));
        await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "outboxStarted");

        var inProgress = Assert.Single((await host.Plugin.CallAsync(Ns, "pending", new { state = "inProgress" })).EnumerateArray());
        Assert.Equal(op.Identifier, inProgress.Str("id"));

        var canceled = await host.Plugin.CallAsync(Ns, "cancel", new { id = op.Identifier });

        Assert.Equal("n-hold", canceled.Str("entityId"));
        await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "outboxCanceled" && e.Str("operationId") == op.Identifier);
        Assert.Equal(0, (await host.Plugin.CallAsync(Ns, "pending")).GetArrayLength());
        Assert.Empty(host.AppDelegate.Sent);

        var missing = await Assert.ThrowsAsync<HttpRequestException>(() => host.Plugin.CallAsync(Ns, "cancel", new { id = op.Identifier }));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task CancelAll_EmptiesTheOutbox_AndTheFeedSaysCleared()
    {
        await using var host = await SyncTestHost.StartAsync();
        await host.Manager.Queue(SyncVerb.Create, new Note("first", "hold"));
        await host.Manager.Queue(SyncVerb.Create, new Note("second", "hold"));
        Assert.Equal(2, (await host.Plugin.CallAsync(Ns, "status")).GetProperty("pending").GetInt32());

        var result = await host.Plugin.CallAsync(Ns, "cancel_all");

        Assert.Equal(2, result.GetProperty("canceled").GetInt32());
        Assert.Equal(0, result.GetProperty("remaining").GetInt32());
        await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "outboxCleared");
        Assert.Empty(host.AppDelegate.Sent);
    }

    [Fact]
    public async Task Pending_FiltersByEndpointAndState()
    {
        await using var host = await SyncTestHost.StartAsync();
        await host.Manager.Queue(SyncVerb.Create, new Note("held", "hold"));
        await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "outboxStarted");
        await host.Manager.Queue(SyncVerb.Delete, new Photo("p1", "beach"));

        Assert.Equal(["held"], (await host.Plugin.CallAsync(Ns, "pending", new { endpoint = "Note" })).EnumerateArray().Select(o => o.Str("entityId")));
        var photo = Assert.Single((await host.Plugin.CallAsync(Ns, "pending", new { state = "pending" })).EnumerateArray());
        Assert.Equal("p1", photo.Str("entityId"));
        Assert.Equal("delete", photo.Str("verb"));
        Assert.Null(photo.Str("payload"));

        var byState = (await host.Plugin.CallAsync(Ns, "status")).GetProperty("pendingByState");
        Assert.Equal(1, byState.GetProperty("inProgress").GetInt32());
        Assert.Equal(1, byState.GetProperty("pending").GetInt32());
    }

    [Fact]
    public async Task PayloadCapture_CanBeTurnedOff()
    {
        await using var host = await SyncTestHost.StartAsync(o => o.CapturePayloads = false);
        await host.Manager.Queue(SyncVerb.Create, new Note("secret", "hold"));
        await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "outboxStarted");

        Assert.Null(Assert.Single((await host.Plugin.CallAsync(Ns, "pending")).EnumerateArray()).Str("payload"));
        Assert.All(await host.Plugin.ReadStreamAsync(Ns, "events"), e => Assert.Null(e.Str("payload")));
    }

    [Fact]
    public async Task Clear_EmptiesTheFeedAndTotals_NotTheOutbox()
    {
        await using var host = await SyncTestHost.StartAsync();
        await host.Plugin.CallAsync(Ns, "pull_all");
        await host.Manager.Queue(SyncVerb.Create, new Note("kept", "hold"));

        await host.Plugin.CallAsync(Ns, "clear");

        Assert.Empty(await host.Plugin.ReadStreamAsync(Ns, "events"));
        var status = await host.Plugin.CallAsync(Ns, "status");
        Assert.Equal(0, status.GetProperty("totals").GetProperty("pulls").GetInt32());
        Assert.Null(status.Str("lastPull"));
        Assert.Equal(1, status.GetProperty("pending").GetInt32());
        // Shiny's own cursor is untouched.
        Assert.Equal("c1", status.GetProperty("endpoints").EnumerateArray().Single(e => e.Str("name") == "Note").Str("cursor"));
    }

    [Fact]
    public async Task WithoutDataSync_StatusSaysSo_AndToolsConflict()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddShinyDataSyncDevFlow();
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        var status = await host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("managerRegistered").GetBoolean());
        Assert.Equal(0, status.GetProperty("endpoints").GetArrayLength());

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "pending"));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
    }

    [Fact]
    public void Registering_Twice_AddsThePluginOnce_AndNoDelegate()
    {
        var services = new ServiceCollection().AddShinyDataSyncDevFlow().AddShinyDataSyncDevFlow();
        Assert.Single(services, d => d.ServiceType == typeof(DataSyncDevFlowRecorder));
        Assert.Single(services, d => d.ServiceType == typeof(DevFlowExtensionRegistration));
        // An extra delegate could answer OnConflict for the app; the plugin must not add one.
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(IDataSyncDelegate));
    }
}
