using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shiny.Net.Http;
using Shiny.Net.Http.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

// The plain net10.0 Shiny.Net.Http ships a real managed transfer manager (HttpClientHttpTransferManager),
// so these tests run real transfers through Shiny's own manager, store and delegates, against an
// in-process HTTP server (TransfersTestHost).
public class HttpTransfersPluginTests
{
    const string Ns = HttpTransfersDevFlowExtension.ExtensionNamespace;
    const string Base = "http://transfers.test";

    [Fact]
    public async Task Status_ReportsTheManagerAndTheAppsDelegates()
    {
        await using var host = await TransfersTestHost.StartAsync();

        var status = await host.Plugin.CallAsync(Ns, "status");

        Assert.True(status.GetProperty("managerRegistered").GetBoolean());
        Assert.Equal("HttpClientHttpTransferManager", status.Str("manager"));
        Assert.True(status.GetProperty("monitoring").GetBoolean());
        Assert.Equal(0, status.GetProperty("active").GetInt32());
        Assert.Equal([nameof(AppTransferDelegate)], status.GetProperty("appDelegates").EnumerateArray().Select(d => d.GetString()));
        Assert.Contains("only while the DevFlow agent runs", status.Str("note"));
        Assert.Equal(0, status.GetProperty("errors").GetArrayLength());
    }

    [Fact]
    public async Task QueueTest_DownloadsTheFile_AndTheFeedFollowsIt()
    {
        await using var host = await TransfersTestHost.StartAsync();

        var queued = await host.Plugin.CallAsync(Ns, "queue_test", new { url = $"{Base}/files/5000", fileName = "test.bin" });
        var id = queued.Str("id")!;
        Assert.StartsWith("devflow-test-", id);
        Assert.Equal("download", queued.Str("direction"));
        Assert.True(queued.GetProperty("test").GetBoolean());

        var completed = await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "completed" && e.Str("id") == id);
        Assert.Equal(5000, completed.GetProperty("bytesTransferred").GetInt64());
        Assert.Equal(100, completed.GetProperty("percent").GetDouble());
        Assert.Equal(5000, new FileInfo(queued.Str("localFilePath")!).Length);

        var kinds = (await host.Plugin.ReadStreamAsync(Ns, "events")).Where(e => e.Str("id") == id).Select(e => e.Str("kind")).ToList();
        Assert.Equal("queued", kinds[0]);
        Assert.Contains("progress", kinds);
        Assert.Equal("completed", kinds[^1]);
        Assert.Single(kinds, k => k == "completed");

        // As the tool says: the app's own delegate is called for the test download too.
        Assert.Contains(id, host.AppDelegate.Completed);
        Assert.Equal(1, (await host.Plugin.CallAsync(Ns, "status")).GetProperty("completed").GetInt32());
        File.Delete(queued.Str("localFilePath")!);
    }

    [Fact]
    public async Task FailedTransfer_IsRecordedWithItsStatusCode()
    {
        await using var host = await TransfersTestHost.StartAsync();

        // Queued by the app, not the plugin.
        await host.Manager.Queue(new HttpTransferRequest("report", $"{Base}/missing", TransferType.Download, host.PathFor("report.pdf")));

        var failed = await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "failed");
        Assert.Equal("report", failed.Str("id"));
        Assert.Equal(404, failed.GetProperty("statusCode").GetInt32());
        Assert.Contains("HttpRequestException", failed.Str("error"));
        Assert.False(failed.GetProperty("test").GetBoolean());
        Assert.Contains(("report", 404), host.AppDelegate.Errors);

        var status = await host.Plugin.CallAsync(Ns, "status");
        Assert.Equal(1, status.GetProperty("failed").GetInt32());
        Assert.StartsWith("report: HTTP 404 HttpRequestException", status.Str("lastError"));
        Assert.Single(await host.Plugin.ReadStreamAsync(Ns, "events"), e => e.Str("kind") == "failed");
    }

    [Fact]
    public async Task Transfers_PauseResumeAndCancel_ARunningDownload()
    {
        await using var host = await TransfersTestHost.StartAsync();
        await host.Manager.Queue(new HttpTransferRequest("video", $"{Base}/slow", TransferType.Download, host.PathFor("video.mp4")));
        await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "progress" && e.Str("id") == "video");

        var listed = Assert.Single((await host.Plugin.CallAsync(Ns, "transfers")).EnumerateArray());
        Assert.Equal("video", listed.Str("id"));
        Assert.Equal($"{Base}/slow", listed.Str("uri"));
        Assert.Equal("GET", listed.Str("method"));
        Assert.Equal("download", listed.Str("direction"));
        Assert.Equal("inProgress", listed.Str("status"));
        Assert.Equal(65536, listed.GetProperty("bytesToTransfer").GetInt64());

        var paused = await host.Plugin.CallAsync(Ns, "pause", new { id = "video" });
        Assert.Equal("inProgress", paused.Str("before"));
        Assert.Equal("paused", paused.Str("after"));
        Assert.True(paused.GetProperty("changed").GetBoolean());
        var pausedEvent = await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "paused");
        Assert.Equal("paused", pausedEvent.Str("status"));

        // Shiny ignores a pause of a paused transfer; the result says so.
        var again = await host.Plugin.CallAsync(Ns, "pause", new { id = "video" });
        Assert.False(again.GetProperty("changed").GetBoolean());

        var resumed = await host.Plugin.CallAsync(Ns, "resume", new { id = "video" });
        Assert.Equal("paused", resumed.Str("before"));
        Assert.True(resumed.GetProperty("changed").GetBoolean());
        await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "resumed" && e.Str("id") == "video");

        var canceled = await host.Plugin.CallAsync(Ns, "cancel", new { id = "video" });
        Assert.True(canceled.GetProperty("removed").GetBoolean());
        await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "canceled" && e.Str("id") == "video");
        Assert.Equal(0, (await host.Plugin.CallAsync(Ns, "transfers")).GetArrayLength());
        Assert.Single(await host.Plugin.ReadStreamAsync(Ns, "events"), e => e.Str("kind") == "paused");
    }

    [Fact]
    public async Task DroppedConnection_ShowsAsPausedByNoNetwork()
    {
        await using var host = await TransfersTestHost.StartAsync();

        // The manager raises no UpdateReceived for this; the plugin sees it in the transfer store.
        await host.Manager.Queue(new HttpTransferRequest("sync", $"{Base}/drop", TransferType.Download, host.PathFor("sync.db")));

        var paused = await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "paused" && e.Str("id") == "sync");
        Assert.Equal("pausedByNoNetwork", paused.Str("status"));
        Assert.Empty(host.AppDelegate.Errors);
    }

    [Fact]
    public async Task Transfers_FiltersByStatusAndText()
    {
        await using var host = await TransfersTestHost.StartAsync();
        await host.Manager.Queue(new HttpTransferRequest("a", $"{Base}/slow", TransferType.Download, host.PathFor("a.bin")));
        await host.Manager.Queue(new HttpTransferRequest("b", $"{Base}/slow?b", TransferType.Download, host.PathFor("b.bin")));
        await host.Manager.Pause("b");

        var paused = await host.Plugin.CallAsync(Ns, "transfers", new { status = "paused" });
        Assert.Equal(["b"], paused.EnumerateArray().Select(t => t.Str("id")));

        var byText = await host.Plugin.CallAsync(Ns, "transfers", new { contains = "?B" });
        Assert.Equal(["b"], byText.EnumerateArray().Select(t => t.Str("id")));

        var status = await host.Plugin.CallAsync(Ns, "status");
        Assert.Equal(2, status.GetProperty("active").GetInt32());
        Assert.Equal(1, status.GetProperty("byStatus").GetProperty("paused").GetInt32());
    }

    [Fact]
    public async Task CancelAll_RemovesEveryTransfer_AndTheFeedSaysCleared()
    {
        await using var host = await TransfersTestHost.StartAsync();
        await host.Manager.Queue(new HttpTransferRequest("one", $"{Base}/slow", TransferType.Download, host.PathFor("one.bin")));
        await host.Manager.Queue(new HttpTransferRequest("two", $"{Base}/slow", TransferType.Download, host.PathFor("two.bin")));

        var result = await host.Plugin.CallAsync(Ns, "cancel_all");

        Assert.Equal(2, result.GetProperty("canceled").GetInt32());
        Assert.Equal(0, result.GetProperty("remaining").GetInt32());
        var cleared = await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "cleared");
        Assert.Equal(2, cleared.GetProperty("count").GetInt32());
        Assert.Equal(0, (await host.Plugin.CallAsync(Ns, "transfers")).GetArrayLength());
    }

    [Fact]
    public async Task Actions_OnAnUnknownTransfer_AreNotFound()
    {
        await using var host = await TransfersTestHost.StartAsync();

        foreach (var tool in new[] { "cancel", "pause", "resume" })
        {
            var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.Plugin.CallAsync(Ns, tool, new { id = "nope" }));
            Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        }
    }

    [Fact]
    public async Task QueueTest_RejectsAnythingButAnHttpUrl()
    {
        await using var host = await TransfersTestHost.StartAsync();

        foreach (var url in new[] { "file:///etc/passwd", "not a url", "" })
        {
            var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.Plugin.CallAsync(Ns, "queue_test", new { url }));
            Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode);
        }
        var path = await Assert.ThrowsAsync<HttpRequestException>(() => host.Plugin.CallAsync(Ns, "queue_test", new { url = $"{Base}/files/1", fileName = "../escape.bin" }));
        Assert.Equal(HttpStatusCode.BadRequest, path.StatusCode);
        Assert.Empty(await host.Manager.GetTransfers());
    }

    [Fact]
    public async Task Clear_EmptiesTheFeedAndTotals_NotTheTransfers()
    {
        await using var host = await TransfersTestHost.StartAsync();
        await host.Manager.Queue(new HttpTransferRequest("x", $"{Base}/missing", TransferType.Download, host.PathFor("x.bin")));
        await host.Plugin.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "failed");
        await host.Manager.Queue(new HttpTransferRequest("y", $"{Base}/slow", TransferType.Download, host.PathFor("y.bin")));

        await host.Plugin.CallAsync(Ns, "clear");

        Assert.Empty(await host.Plugin.ReadStreamAsync(Ns, "events"));
        var status = await host.Plugin.CallAsync(Ns, "status");
        Assert.Equal(0, status.GetProperty("failed").GetInt32());
        Assert.Null(status.Str("lastError"));
        Assert.Equal(1, status.GetProperty("active").GetInt32());
    }

    [Fact]
    public async Task WithoutATransferManager_StatusSaysSo_AndToolsConflict()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddShinyHttpTransfersDevFlow();
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        var status = await host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("managerRegistered").GetBoolean());
        Assert.False(status.GetProperty("monitoring").GetBoolean());

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "transfers"));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
    }

    [Fact]
    public void Registering_Twice_AddsThePluginOnce()
    {
        var services = new ServiceCollection().AddShinyHttpTransfersDevFlow().AddShinyHttpTransfersDevFlow();
        Assert.Single(services, d => d.ServiceType == typeof(HttpTransfersDevFlowRecorder));
        Assert.Single(services, d => d.ServiceType == typeof(IHttpTransferDelegate));
        Assert.Single(services, d => d.ServiceType == typeof(DevFlowExtensionRegistration));
    }

    // ---- the recorder on its own, with a clock the test controls ----

    [Fact]
    public void Progress_IsThrottledToStepsAndInterval()
    {
        var clock = new ManualClock();
        var recorder = new HttpTransfersDevFlowRecorder(new HttpTransfersDevFlowOptions(), clock);
        var request = new HttpTransferRequest("big", $"{Base}/big", TransferType.Download, "/tmp/big");

        void Progress(long bytes, double afterSeconds = 0.1)
        {
            clock.Advance(TimeSpan.FromSeconds(afterSeconds));
            recorder.OnUpdate(new HttpTransferResult(request, HttpTransferState.InProgress, new TransferProgress(0, 1000, bytes), null));
        }

        Progress(0);        // first: published
        Progress(30);       // 3%: no
        Progress(70);       // 7%: no
        Progress(120);      // 12%: new 10% step
        Progress(150);      // 15%: no
        Progress(160, 1.1); // a second since the last event
        Progress(1000);     // 100%

        var events = Read(recorder);
        Assert.Equal([0d, 12d, 16d, 100d], events.Select(e => e.GetProperty("percent").GetDouble()));
        Assert.All(events, e => Assert.Equal("progress", e.Str("kind")));
    }

    [Fact]
    public void Progress_WorksOutTheSpeed_WhenShinyReportsNone()
    {
        var clock = new ManualClock();
        var recorder = new HttpTransfersDevFlowRecorder(new HttpTransfersDevFlowOptions { ProgressStepPercent = 1 }, clock);
        var request = new HttpTransferRequest("up", $"{Base}/up", TransferType.UploadRaw, "/tmp/up");

        recorder.OnUpdate(new HttpTransferResult(request, HttpTransferState.InProgress, new TransferProgress(0, 100_000, 0), null));
        clock.Advance(TimeSpan.FromSeconds(0.5));
        recorder.OnUpdate(new HttpTransferResult(request, HttpTransferState.InProgress, new TransferProgress(0, 100_000, 10_000), null));
        clock.Advance(TimeSpan.FromSeconds(0.5));
        recorder.OnUpdate(new HttpTransferResult(request, HttpTransferState.InProgress, new TransferProgress(7_777, 100_000, 20_000), null));

        var events = Read(recorder);
        Assert.Equal(3, events.Count);
        Assert.Null(events[0].Str("bytesPerSecond"));
        Assert.Equal(20_000, events[1].GetProperty("bytesPerSecond").GetInt64());
        Assert.Equal(7_777, events[2].GetProperty("bytesPerSecond").GetInt64());   // Shiny's own figure wins
        Assert.Equal("upload", events[0].Str("direction"));
        Assert.Equal("POST", events[0].Str("method"));
    }

    static List<JsonElement> Read(HttpTransfersDevFlowRecorder recorder)
        => recorder.Events.Read(0, 1000).Events.Select(e => e.Data).ToList();

    sealed class ManualClock : TimeProvider
    {
        DateTimeOffset now = new(2026, 10, 31, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan by) => now += by;
    }
}
