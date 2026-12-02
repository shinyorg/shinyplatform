using System.Net;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Shiny.Sqlite.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

public sealed class SqlitePluginTests : IDisposable
{
    const string Ns = SqliteDevFlowExtension.ExtensionNamespace;

    readonly string root = Path.Combine(Path.GetTempPath(), "sqlite-devflow-" + Guid.NewGuid().ToString("N"));
    readonly string appData;
    readonly string dbPath;

    public SqlitePluginTests()
    {
        appData = Directory.CreateDirectory(Path.Combine(root, "data")).FullName;
        dbPath = Path.Combine(appData, "app.db");
        // The app's own database, made the way an app would.
        Exec("""
            PRAGMA journal_mode = WAL;
            CREATE TABLE customers (id INTEGER PRIMARY KEY, name TEXT NOT NULL UNIQUE, tier TEXT DEFAULT 'free');
            CREATE TABLE orders (
                id INTEGER PRIMARY KEY,
                customer_id INTEGER NOT NULL REFERENCES customers(id) ON DELETE CASCADE,
                total REAL NOT NULL,
                note TEXT,
                photo BLOB,
                total_cents INTEGER GENERATED ALWAYS AS (CAST(total * 100 AS INTEGER)) VIRTUAL);
            CREATE INDEX ix_orders_customer ON orders(customer_id);
            CREATE TABLE settings (key TEXT PRIMARY KEY, value TEXT) WITHOUT ROWID;
            CREATE VIEW big_orders AS SELECT * FROM orders WHERE total > 100;
            CREATE TRIGGER trg_orders AFTER INSERT ON orders BEGIN SELECT 1; END;
            INSERT INTO customers (name, tier) VALUES ('bob', 'gold'), ('alice', 'free'), ('carol', 'free');
            INSERT INTO orders (customer_id, total, note) VALUES (1, 10, 'first'), (1, 250, NULL), (2, 99.5, 'x');
            INSERT INTO settings VALUES ('theme', 'dark');
            """);
    }

    [Fact]
    public async Task Status_UsesTheAppsProvider()
    {
        await using var host = Start();

        var status = await host.CallAsync(Ns, "status");
        Assert.True(status.GetProperty("providerAvailable").GetBoolean(), status.Str("providerError"));
        Assert.StartsWith("3.", status.Str("sqliteVersion"));
        Assert.Equal("e_sqlite3", status.Str("nativeLibrary"));
        Assert.Contains("orders", status.GetProperty("registeredDatabases").EnumerateArray().Select(e => e.GetString()));
    }

    [Fact]
    public async Task Databases_FindsSqliteFilesByExtensionAndHeader()
    {
        Directory.CreateDirectory(Path.Combine(appData, "nested"));
        File.Copy(dbPath, Path.Combine(appData, "nested", "copy.sqlite3"));
        File.WriteAllText(Path.Combine(appData, "litedb.db"), "not a sqlite database at all");
        File.WriteAllText(Path.Combine(appData, "new.db"), "");
        File.Copy(dbPath, Path.Combine(appData, "noext.bin"));
        await using var host = Start();

        var found = (await host.CallAsync(Ns, "databases")).EnumerateArray().ToList();
        var names = found.Select(d => d.Str("name")).ToList();
        Assert.Contains("appData/nested/copy.sqlite3", names);
        Assert.Contains("appData/new.db", names);
        Assert.DoesNotContain("appData/litedb.db", names);
        Assert.DoesNotContain("appData/noext.bin", names);
        Assert.DoesNotContain(names, n => n!.EndsWith("-wal") || n.EndsWith("-shm"));

        // app.db is registered as "orders", so it is listed once, under that name.
        var registered = Assert.Single(found, d => d.Str("fullPath") == dbPath);
        Assert.Equal("orders", registered.Str("name"));
        Assert.Equal("app.db", registered.Str("path"));
        Assert.True(registered.GetProperty("registered").GetBoolean());

        var any = (await host.CallAsync(Ns, "databases", new { anyExtension = true })).EnumerateArray();
        Assert.Contains(any, d => d.Str("name") == "appData/noext.bin");
    }

    [Fact]
    public async Task Schema_DescribesTablesViewsIndexesKeysAndTriggers()
    {
        await using var host = Start();

        var schema = await host.CallAsync(Ns, "schema", new { database = "appData/app.db" });
        Assert.Equal("wal", schema.Str("journalMode"));
        var tables = schema.GetProperty("tables").EnumerateArray().ToList();

        var orders = Assert.Single(tables, t => t.Str("name") == "orders");
        Assert.Equal(3, orders.GetProperty("rowCount").GetInt64());
        Assert.True(orders.GetProperty("hasRowId").GetBoolean());
        var columns = orders.GetProperty("columns").EnumerateArray().ToList();
        Assert.Equal(1, columns.Single(c => c.Str("name") == "id").GetProperty("primaryKey").GetInt32());
        Assert.Equal("virtual", columns.Single(c => c.Str("name") == "total_cents").Str("generated"));
        Assert.Contains(orders.GetProperty("indexes").EnumerateArray(), i => i.Str("name") == "ix_orders_customer");
        var fk = Assert.Single(orders.GetProperty("foreignKeys").EnumerateArray());
        Assert.Equal("customers", fk.Str("table"));
        Assert.Equal("CASCADE", fk.Str("onDelete"));

        Assert.False(tables.Single(t => t.Str("name") == "settings").GetProperty("hasRowId").GetBoolean());
        Assert.Equal("view", tables.Single(t => t.Str("name") == "big_orders").Str("type"));
        Assert.Contains(schema.GetProperty("triggers").EnumerateArray(), t => t.Str("name") == "trg_orders");
    }

    [Fact]
    public async Task Rows_PagesWithRowIdsFilterAndTotal()
    {
        await using var host = Start();

        var page = await host.CallAsync(Ns, "rows", new { database = "app.db", table = "orders", limit = 2 });
        Assert.Equal(3, page.GetProperty("total").GetInt64());
        Assert.True(page.GetProperty("truncated").GetBoolean());
        Assert.Equal([1L, 2L], page.GetProperty("rowIds").EnumerateArray().Select(r => r.GetInt64()));
        Assert.Equal("id", page.GetProperty("columns")[0].GetString());
        Assert.Equal(2, page.GetProperty("rows").GetArrayLength());

        var rest = await host.CallAsync(Ns, "rows", new { database = "app.db", table = "orders", limit = 2, offset = 2 });
        Assert.False(rest.GetProperty("truncated").GetBoolean());
        Assert.Single(rest.GetProperty("rows").EnumerateArray());

        var filtered = await host.CallAsync(Ns, "rows", new
        {
            database = "app.db",
            table = "customers",
            columns = new[] { "name" },
            where = "tier = @tier",
            orderBy = "name desc",
            parameters = new { tier = "free" }
        });
        Assert.Equal(2, filtered.GetProperty("total").GetInt64());
        Assert.Equal(["carol", "alice"], filtered.GetProperty("rows").EnumerateArray().Select(r => r[0].GetString()));

        var withoutRowId = await host.CallAsync(Ns, "rows", new { database = "app.db", table = "settings" });
        Assert.Equal(JsonValueKind.Null, withoutRowId.GetProperty("rowIds").ValueKind);
    }

    [Fact]
    public async Task Query_IsReadOnly()
    {
        await using var host = Start();

        var result = await host.CallAsync(Ns, "query", new
        {
            database = "orders",
            sql = "SELECT name FROM customers WHERE id = ?1; SELECT COUNT(*) AS n FROM orders",
            parameters = new object[] { 2 }
        });
        var sets = result.GetProperty("resultSets").EnumerateArray().ToList();
        Assert.Equal(2, sets.Count);
        Assert.Equal("alice", sets[0].GetProperty("rows")[0][0].GetString());
        Assert.Equal(3, sets[1].GetProperty("rows")[0][0].GetInt64());

        var write = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "query", new { database = "orders", sql = "DELETE FROM orders" }));
        Assert.Equal(HttpStatusCode.Conflict, write.StatusCode);
        Assert.Contains("execute", write.Message);
        Assert.Equal(3L, Scalar("SELECT COUNT(*) FROM orders"));

        var bad = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "query", new { database = "orders", sql = "SELEC nope" }));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Execute_RunsAScriptInOneTransaction_AndRollsBackOnError()
    {
        await using var host = Start();

        var ok = await host.CallAsync(Ns, "execute", new
        {
            database = "orders",
            sql = "INSERT INTO customers (name) VALUES (@a); INSERT INTO customers (name) VALUES (@b) RETURNING id, name",
            parameters = new { a = "dave", b = "erin" }
        });
        Assert.Equal(2, ok.GetProperty("rowsAffected").GetInt32());
        var returned = Assert.Single(ok.GetProperty("resultSets").EnumerateArray());
        Assert.Equal("erin", returned.GetProperty("rows")[0][1].GetString());
        Assert.Equal(5, ok.GetProperty("rowIds")[0].GetInt64());

        var failed = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "execute", new
        {
            database = "orders",
            sql = "INSERT INTO customers (name) VALUES ('frank'); INSERT INTO customers (name) VALUES ('bob')"
        }));
        Assert.Equal(HttpStatusCode.BadRequest, failed.StatusCode);
        Assert.Contains("UNIQUE", failed.Message);
        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM customers WHERE name = 'frank'"));

        // Some statements can't run in a transaction.
        await host.CallAsync(Ns, "execute", new { database = "orders", sql = "VACUUM", transaction = false });
    }

    [Fact]
    public async Task InsertUpdateDelete_ChangeOneRowAtATime()
    {
        await using var host = Start();

        var inserted = await host.CallAsync(Ns, "insert", new
        {
            database = "orders",
            table = "orders",
            rows = new object[]
            {
                new { customer_id = 3, total = 5.25, photo = new Dictionary<string, string> { ["$base64"] = Convert.ToBase64String([1, 2, 3]) } },
                new { customer_id = 3, total = 6 }
            }
        });
        Assert.Equal(2, inserted.GetProperty("rowsAffected").GetInt32());
        var ids = inserted.GetProperty("rowIds").EnumerateArray().Select(i => i.GetInt64()).ToList();
        Assert.Equal([4L, 5L], ids);

        var blob = await host.CallAsync(Ns, "rows", new { database = "orders", table = "orders", columns = new[] { "photo" }, where = "id = 4" });
        var photo = blob.GetProperty("rows")[0][0];
        Assert.Equal(new byte[] { 1, 2, 3 }, Convert.FromBase64String(photo.GetProperty("$base64").GetString()!));
        Assert.Equal(3, photo.GetProperty("length").GetInt32());

        await host.CallAsync(Ns, "update", new { database = "orders", table = "orders", rowId = 4, values = new { note = "edited", total = 7 } });
        Assert.Equal("edited", Scalar("SELECT note FROM orders WHERE id = 4"));

        // Matches two rows: refused, and nothing changes.
        var many = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "update", new { database = "orders", table = "customers", key = new { tier = "free" }, values = new { tier = "pro" } }));
        Assert.Equal(HttpStatusCode.Conflict, many.StatusCode);
        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM customers WHERE tier = 'pro'"));

        // A key with the old value only matches if the app hasn't changed it.
        var stale = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "update", new { database = "orders", table = "orders", key = new { id = 4, note = "old" }, values = new { note = "x" } }));
        Assert.Equal(HttpStatusCode.NotFound, stale.StatusCode);

        // Null in a key matches NULL; WITHOUT ROWID tables go by key.
        await host.CallAsync(Ns, "update", new { database = "orders", table = "orders", key = new { id = 2, note = (string?)null }, values = new { note = "was null" } });
        Assert.Equal("was null", Scalar("SELECT note FROM orders WHERE id = 2"));
        await host.CallAsync(Ns, "update", new { database = "orders", table = "settings", key = new { key = "theme" }, values = new { value = "light" } });
        Assert.Equal("light", Scalar("SELECT value FROM settings WHERE key = 'theme'"));

        await host.CallAsync(Ns, "delete", new { database = "orders", table = "orders", rowId = 5 });
        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM orders WHERE id = 5"));

        var unknown = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "insert", new { database = "orders", table = "orders", values = new { nope = 1 } }));
        Assert.Contains("nope", unknown.Message);
        var view = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "delete", new { database = "orders", table = "big_orders", rowId = 2 }));
        Assert.Equal(HttpStatusCode.NotFound, view.StatusCode);
    }

    [Fact]
    public async Task TheAppKeepsWorking_WhileThePluginReadsAndWrites()
    {
        await using var host = Start();

        // The app holds a connection open with a read transaction in progress, as a long query would.
        using var app = OpenApp();
        using var reading = app.BeginTransaction(deferred: true);
        using (var read = app.CreateCommand())
        {
            read.Transaction = reading;
            read.CommandText = "SELECT COUNT(*) FROM orders";
            Assert.Equal(3L, read.ExecuteScalar());
        }

        // WAL: the plugin writes while the app reads, and the app keeps its snapshot.
        await host.CallAsync(Ns, "insert", new { database = "orders", table = "customers", values = new { name = "zed" } });
        var rows = await host.CallAsync(Ns, "rows", new { database = "orders", table = "customers" });
        Assert.Equal(4, rows.GetProperty("total").GetInt64());
        reading.Commit();

        // And the app can write right after: the plugin holds nothing between calls.
        using var write = app.CreateCommand();
        write.CommandText = "INSERT INTO customers (name) VALUES ('after')";
        Assert.Equal(1, write.ExecuteNonQuery());
    }

    [Fact]
    public async Task APluginWrite_WaitsForTheAppsWriteLock()
    {
        await using var host = Start(o => o.BusyTimeout = TimeSpan.FromSeconds(1));

        using var app = OpenApp();
        var appWrite = app.BeginTransaction();
        using (var command = app.CreateCommand())
        {
            command.Transaction = appWrite;
            command.CommandText = "INSERT INTO customers (name) VALUES ('app')";
            command.ExecuteNonQuery();
        }

        // The app keeps its write transaction past the busy timeout: the plugin gives up and changes nothing.
        var busy = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "insert", new { database = "orders", table = "customers", values = new { name = "plugin" } }));
        Assert.Equal(HttpStatusCode.Conflict, busy.StatusCode);

        // The app commits while the plugin waits: the plugin's write goes through.
        var pending = host.CallAsync(Ns, "insert", new { database = "orders", table = "customers", values = new { name = "plugin" } });
        await Task.Delay(200);
        appWrite.Commit();
        appWrite.Dispose();
        await pending;
        Assert.Equal(1L, Scalar("SELECT COUNT(*) FROM customers WHERE name IN ('app')"));
        Assert.Equal(1L, Scalar("SELECT COUNT(*) FROM customers WHERE name IN ('plugin')"));
    }

    [Fact]
    public async Task Statements_AreRecordedInTheStream()
    {
        await using var host = Start();
        await host.CallAsync(Ns, "query", new { database = "orders", sql = "SELECT 1" });
        await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "execute", new { database = "orders", sql = "DROP TABLE nope" }));

        var query = await host.WaitForEventAsync(Ns, "statements", e => e.Str("tool") == "query");
        Assert.Equal("success", query.Str("outcome"));
        Assert.Equal("SELECT 1", query.Str("sql"));
        Assert.Equal("orders", query.Str("database"));

        var failed = await host.WaitForEventAsync(Ns, "statements", e => e.Str("outcome") == "error");
        Assert.Contains("nope", failed.Str("error"));

        var status = await host.CallAsync(Ns, "status");
        Assert.Equal(2, status.GetProperty("statementsRun").GetInt32());
        Assert.Equal(1, status.GetProperty("failures").GetInt32());
    }

    [Fact]
    public async Task Databases_OutsideTheFolders_AreRefused_AndMissingOnesAreNotCreated()
    {
        var outside = Path.Combine(root, "outside.db");
        File.Copy(dbPath, outside);
        await using var host = Start();

        var refused = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "schema", new { database = outside }));
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);

        var missing = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "schema", new { database = "appData/typo.db" }));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.False(File.Exists(Path.Combine(appData, "typo.db")));
    }

    [Fact]
    public async Task ReadOnly_MapsOnlyTheReadTools()
    {
        await using var host = Start(o => o.ReadOnly = true);

        var tools = (await host.GetExtensionAsync(Ns)).Tools.Select(t => t.Name).ToList();
        Assert.Contains("query", tools);
        Assert.DoesNotContain("execute", tools);
        Assert.DoesNotContain("insert", tools);
        Assert.DoesNotContain("update", tools);
        Assert.DoesNotContain("delete", tools);
    }

    PluginHost Start(Action<SqliteDevFlowOptions>? configure = null)
    {
        var services = new ServiceCollection();
        // What the app adds in a debug build. The agent finds the plugin in the services.
        services.AddShinySqliteDevFlow(o =>
        {
            o.AddFolder("appData", appData).RemoveFolder("cache").RemoveFolder("documents").RemoveFolder("temp");
            o.AddDatabase("orders", dbPath);
            configure?.Invoke(o);
        });
        return PluginHost.Start(services.BuildServiceProvider());
    }

    SqliteConnection OpenApp()
    {
        var connection = new SqliteConnection($"Data Source={dbPath};Pooling=False");
        connection.Open();
        return connection;
    }

    void Exec(string sql)
    {
        using var connection = OpenApp();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    object? Scalar(string sql)
    {
        using var connection = OpenApp();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(root, true);
        }
        catch (IOException)
        {
        }
    }
}
