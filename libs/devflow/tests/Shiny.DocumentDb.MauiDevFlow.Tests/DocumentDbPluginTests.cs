using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Driver;
using Shiny.DocumentDb;
using Shiny.DocumentDb.MauiDevFlow;
using Shiny.DocumentDb.Sqlite;

// The plugin listens to the stores' process-wide ActivitySource, so two hosts running at once would see each
// other's operations. Run this assembly's tests one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Shiny.MauiDevFlow.Tests;

public sealed class DocumentDbPluginTests : IDisposable
{
    const string Ns = DocumentDbDevFlowExtension.ExtensionNamespace;

    readonly string directory = Path.Combine(Path.GetTempPath(), "docdb-devflow-" + Guid.NewGuid().ToString("N"));

    public DocumentDbPluginTests() => Directory.CreateDirectory(directory);

    [Fact]
    public async Task AppOperations_AppearInTheFeed_WithCollectionDurationAndRows()
    {
        await using var host = await StartAsync();
        var store = host.Services.GetRequiredService<IDocumentStore>();

        await store.Insert(new Order("o1", "bob", 10));
        await store.Insert(new Order("o2", "alice", 250));
        var results = await store.Query<Order>("1 = 1");
        Assert.Equal(2, results.Count);

        var insert = await host.WaitForEventAsync(Ns, "operations", e => e.Str("operation") == "insert");
        Assert.Equal(nameof(Order), insert.Str("collection"));
        Assert.Equal("sqlite", insert.Str("system"));
        Assert.Equal("success", insert.Str("outcome"));
        Assert.True(insert.GetProperty("durationMs").GetDouble() >= 0);
        Assert.False(insert.GetProperty("fromDevFlow").GetBoolean());
        Assert.Null(insert.Str("documents"));

        var query = await host.WaitForEventAsync(Ns, "operations", e => e.Str("operation") == "query" && e.Str("collection") == nameof(Order));
        Assert.Equal(2, query.GetProperty("rows").GetInt64());
    }

    [Fact]
    public async Task StreamedQueries_AreRecordedWhenTheyEnd()
    {
        await using var host = await StartAsync();
        var store = host.Services.GetRequiredService<IDocumentStore>();
        await store.Insert(new Order("o1", "bob", 10));
        await store.Insert(new Order("o2", "bob", 20));

        var seen = 0;
        await foreach (var _ in store.Collection(nameof(Order)).QueryStream("1 = 1"))
            seen++;
        Assert.Equal(2, seen);

        var evt = await host.WaitForEventAsync(Ns, "operations", e => e.Str("operation")?.Contains("stream") == true);
        Assert.Equal("success", evt.Str("outcome"));
        Assert.Equal(nameof(Order), evt.Str("collection"));
        // No row count: the store records it on the metric outside the span's flow (see the README's gaps).
    }

    [Fact]
    public async Task FailedOperations_AreRecordedWithTheError_AndStillThrow()
    {
        await using var host = await StartAsync();
        var store = host.Services.GetRequiredService<IDocumentStore>();
        await store.Insert(new Order("dup", "bob", 1));

        await Assert.ThrowsAnyAsync<Exception>(() => store.Insert(new Order("dup", "bob", 1)));

        var failed = await host.WaitForEventAsync(Ns, "operations", e => e.Str("outcome") == "error");
        Assert.Equal("insert", failed.Str("operation"));
        Assert.Equal(nameof(Order), failed.Str("collection"));
        Assert.False(string.IsNullOrEmpty(failed.Str("error")));

        var status = await host.CallAsync(Ns, "status");
        Assert.Equal(1, status.GetProperty("errors").GetInt32());
    }

    [Fact]
    public async Task Status_ListsTheDefaultAndKeyedStores()
    {
        await using var host = await StartAsync();

        var status = await host.CallAsync(Ns, "status");
        Assert.True(status.GetProperty("recording").GetBoolean());
        Assert.False(status.GetProperty("capturingPayloads").GetBoolean());

        var stores = status.GetProperty("stores").EnumerateArray().ToList();
        var main = Assert.Single(stores, s => s.Str("name") == "default");
        Assert.Equal("sqlite", main.Str("system"));
        Assert.Equal(nameof(SqliteDatabaseProvider), main.Str("provider"));
        Assert.Equal("documents", main.Str("table"));
        var audit = Assert.Single(stores, s => s.Str("name") == "audit");
        Assert.Equal("sqlite", audit.Str("system"));
    }

    [Fact]
    public async Task Collections_ListsEveryCollectionWithItsCount()
    {
        await using var host = await StartAsync();
        var store = host.Services.GetRequiredService<IDocumentStore>();
        await store.Insert(new Order("o1", "bob", 10));
        await store.Insert(new Order("o2", "alice", 20));
        await store.Collection("notes").Insert(new JsonObject { ["id"] = "n1", ["text"] = "hello" });

        var collections = await host.CallAsync(Ns, "collections");
        var orders = Assert.Single(collections.EnumerateArray(), c => c.Str("collection") == nameof(Order));
        Assert.Equal(2, orders.GetProperty("documents").GetInt64());
        Assert.Equal("default", orders.Str("store"));
        Assert.Equal("documents", orders.Str("table"));
        var notes = Assert.Single(collections.EnumerateArray(), c => c.Str("collection") == "notes");
        Assert.Equal(1, notes.GetProperty("documents").GetInt64());
    }

    [Fact]
    public async Task Collections_ReadsAKeyedStore()
    {
        await using var host = await StartAsync();
        var audit = host.Services.GetRequiredKeyedService<IDocumentStore>("audit");
        await audit.Collection("entries").Insert(new JsonObject { ["id"] = "e1", ["what"] = "login" });

        var collections = await host.CallAsync(Ns, "collections", new { store = "audit" });
        var entries = Assert.Single(collections.EnumerateArray());
        Assert.Equal("entries", entries.Str("collection"));
        Assert.Equal("audit", entries.Str("store"));
        Assert.Equal(1, entries.GetProperty("documents").GetInt64());

        var missing = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "collections", new { store = "nope" }));
        Assert.Equal(HttpStatusCode.Conflict, missing.StatusCode);
    }

    [Fact]
    public async Task Query_FiltersSortsAndPages_WithTheTotal()
    {
        await using var host = await StartAsync();
        var store = host.Services.GetRequiredService<IDocumentStore>();
        for (var i = 1; i <= 5; i++)
            await store.Insert(new Order($"o{i}", i % 2 == 0 ? "bob" : "alice", i * 100));

        var result = await host.CallAsync(Ns, "query", new
        {
            collection = nameof(Order),
            where = "customer == 'alice'",
            orderBy = "total:number desc",
            limit = 2
        });

        Assert.Equal(3, result.GetProperty("total").GetInt64());
        Assert.Equal(2, result.GetProperty("returned").GetInt32());
        var documents = result.GetProperty("documents").EnumerateArray().ToList();
        Assert.Equal(["o5", "o3"], documents.Select(d => d.Str("id")));
        Assert.Contains("LIMIT", result.Str("sql"), StringComparison.OrdinalIgnoreCase);

        var next = await host.CallAsync(Ns, "query", new { collection = nameof(Order), where = "customer == 'alice'", orderBy = "total:number desc", limit = 2, offset = 2 });
        Assert.Equal("o1", Assert.Single(next.GetProperty("documents").EnumerateArray()).Str("id"));
    }

    [Fact]
    public async Task Query_WithAFilterTheGrammarRejects_ReportsWhy()
    {
        await using var host = await StartAsync();

        // A bad filter is the caller's mistake: 400 with the reason, not a 500.
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "query", new { collection = nameof(Order), where = "total >>> 'x" }));
        Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
    }

    [Fact]
    public async Task ToolCalls_AreMarkedAsFromDevFlow()
    {
        await using var host = await StartAsync();
        await host.Services.GetRequiredService<IDocumentStore>().Insert(new Order("o1", "bob", 10));

        await host.CallAsync(Ns, "query", new { collection = nameof(Order) });

        var evt = await host.WaitForEventAsync(Ns, "operations", e => e.Str("operation") == "query.count");
        Assert.True(evt.GetProperty("fromDevFlow").GetBoolean());
        var app = await host.WaitForEventAsync(Ns, "operations", e => e.Str("operation") == "insert");
        Assert.False(app.GetProperty("fromDevFlow").GetBoolean());
    }

    [Fact]
    public async Task Get_ReturnsTheDocument_OrNotFound()
    {
        await using var host = await StartAsync();
        await host.Services.GetRequiredService<IDocumentStore>().Insert(new Order("o7", "carol", 77));

        var document = await host.CallAsync(Ns, "get", new { collection = nameof(Order), id = "o7" });
        Assert.Equal("carol", document.Str("customer"));
        Assert.Equal(77, document.GetProperty("total").GetDouble());

        var missing = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "get", new { collection = nameof(Order), id = "zzz" }));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Remove_And_ClearCollection_ChangeTheData()
    {
        await using var host = await StartAsync();
        var store = host.Services.GetRequiredService<IDocumentStore>();
        await store.Insert(new Order("o1", "bob", 10));
        await store.Insert(new Order("o2", "bob", 20));
        await store.Insert(new Order("o3", "bob", 30));

        var removed = await host.CallAsync(Ns, "remove", new { collection = nameof(Order), id = "o1" });
        Assert.True(removed.GetProperty("success").GetBoolean());
        Assert.Null(await store.Get<Order>("o1"));

        var cleared = await host.CallAsync(Ns, "clear_collection", new { collection = nameof(Order) });
        Assert.Equal(2, cleared.GetProperty("removed").GetInt32());
        Assert.Equal(0, await store.Count<Order>());

        var descriptor = await host.GetExtensionAsync(Ns);
        Assert.True(descriptor.Tools.Single(t => t.Name == "remove").Annotations!.Destructive);
        Assert.True(descriptor.Tools.Single(t => t.Name == "clear_collection").Annotations!.Destructive);
    }

    [Fact]
    public async Task CapturePayloads_AddsTheWrittenJsonToTheOperation()
    {
        await using var host = await StartAsync(o => o.CapturePayloads = true);
        var store = host.Services.GetRequiredService<IDocumentStore>();

        await store.Insert(new Order("p1", "dave", 42));

        var insert = await host.WaitForEventAsync(Ns, "operations", e => e.Str("operation") == "insert");
        var document = Assert.Single(insert.GetProperty("documents").EnumerateArray());
        Assert.Equal("insert", document.Str("operation"));
        Assert.Equal("p1", document.Str("id"));
        Assert.Contains("\"dave\"", document.Str("json"));

        var status = await host.CallAsync(Ns, "status");
        Assert.True(status.GetProperty("capturingPayloads").GetBoolean());
    }

    [Fact]
    public async Task Clear_EmptiesTheFeedAndCounters()
    {
        await using var host = await StartAsync();
        await host.Services.GetRequiredService<IDocumentStore>().Insert(new Order("o1", "bob", 10));
        await host.WaitForEventAsync(Ns, "operations", e => e.Str("operation") == "insert");

        await host.CallAsync(Ns, "clear");

        Assert.Empty(await host.ReadStreamAsync(Ns, "operations"));
        var status = await host.CallAsync(Ns, "status");
        Assert.Equal(0, status.GetProperty("operations").GetInt32());
    }

    [Fact]
    public void RegisteringTwice_AddsThePluginOnce()
    {
        var services = new ServiceCollection().AddShinyDocumentDbDevFlow().AddShinyDocumentDbDevFlow(o => o.CapturePayloads = true);
        Assert.Single(services, d => d.ServiceType == typeof(DocumentDbDevFlowRecorder));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(IDocumentInterceptor));
    }

    async Task<PluginHost> StartAsync(Action<DocumentDbDevFlowOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddDocumentStore(o => o.DatabaseProvider = new SqliteDatabaseProvider($"Data Source={Path.Combine(directory, "app.db")}"));
        services.AddDocumentStore("audit", o => o.DatabaseProvider = new SqliteDatabaseProvider($"Data Source={Path.Combine(directory, "audit.db")}"));

        // What the app adds in a debug build. The agent finds the plugin in the services.
        services.AddShinyDocumentDbDevFlow(configure);

        var host = PluginHost.Start(services.BuildServiceProvider());

        // The plugin starts listening when the agent starts it; wait for that so no operation is missed.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!(await host.CallAsync(Ns, "status")).GetProperty("recording").GetBoolean())
        {
            if (DateTime.UtcNow > deadline)
                throw new Xunit.Sdk.XunitException("The plugin did not start recording.");
            await Task.Delay(20);
        }
        return host;
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(directory, recursive: true); } catch (IOException) { }
    }
}

public sealed record Order(string Id, string Customer, double Total);
