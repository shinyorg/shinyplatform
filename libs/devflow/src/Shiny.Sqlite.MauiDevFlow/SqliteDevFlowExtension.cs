using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Sqlite.MauiDevFlow;

/// <summary>
/// DevFlow plugin for the app's SQLite databases. Registered by
/// <see cref="SqliteDevFlowServiceCollectionExtensions.AddShinySqliteDevFlow"/>.
/// </summary>
public sealed class SqliteDevFlowExtension : DevFlowExtension
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.sqlite";

    const string Category = "sqlite";

    const string DatabaseParameters = """
        "database": { "type": "string", "description": "The database: a name from the databases tool (e.g. 'appData/app.db'), a name the app registered, or a file name when only one database has it." },
        "password": { "type": "string", "description": "Key for a SQLCipher database, when the app ships a SQLCipher provider and didn't register the key." }
        """;

    const string ParametersParameter = """
        "parameters": { "description": "Values for the SQL's parameters: an object binds by name ({\"id\": 1} fills @id, $id or :id), an array binds in order to ?1, ?2…. Strings are TEXT, integers INTEGER, other numbers REAL, booleans 1/0, {\"$base64\": \"…\"} a BLOB.", "type": ["object", "array"] }
        """;

    const string KeyParameters = """
        "rowId": { "type": "integer", "description": "The row's rowid, as returned by rows." },
        "key": { "type": "object", "description": "Column values that pick the row, ANDed together, e.g. {\"id\": 7}. null matches NULL. Add the old values of other columns to change the row only if the app hasn't changed it since you read it." },
        "allowMany": { "type": "boolean", "description": "Allow more than one row to change. Without it, a key that matches several rows changes nothing and fails." }
        """;

    static readonly string[] RowIdNames = ["rowid", "_rowid_", "oid"];

    readonly SqliteDevFlowOptions options;
    readonly SqliteDatabases databases;
    readonly DevFlowEventStream statements;
    int statementCount;
    int failureCount;

    /// <summary>Created by the DevFlow agent from the app's services.</summary>
    public SqliteDevFlowExtension(SqliteDevFlowOptions options)
        : base(
            ExtensionNamespace,
            "SQLite: find the app's databases, read their schema, page through tables, and select, insert, update and delete against the live file while the app keeps using it.")
    {
        this.options = options;
        databases = new SqliteDatabases(options);
        statements = new DevFlowEventStream(options.Capacity);
    }

    /// <summary>Tools are published to MCP as <c>ext_sqlite_*</c>.</summary>
    public override string? ToolPrefix => "sqlite";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Whether a SQLite provider is available (the plugin uses the one the app ships) and its version, the folders searched for databases, the databases the app registered, whether the plugin is read-only, its lock and query timeouts, and how many statements it has run and seen fail. Call this first.",
            "GET",
            "/status",
            Guard(_ => DevFlowResponse.Json(GetStatus())),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "databases",
            "Finds the app's SQLite databases: files with a database extension (.db, .sqlite, .sqlite3, .db3) and the SQLite header, in every folder or one, plus any the app registered. Shows size, WAL size and whether a rollback journal exists. Use 'name' as the database parameter of the other tools.",
            "GET",
            "/databases",
            Guard(Databases),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "folder": { "type": "string", "description": "Search only this folder: appData, cache, documents, temp or one the app added." },
                    "anyExtension": { "type": "boolean", "description": "Check every file for the SQLite header, whatever its extension. Slower." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "schema",
            "A database's tables and views with their columns (type, not null, default, primary key, generated), indexes, foreign keys, row counts and CREATE SQL, plus triggers, the SQLite version, journal mode, page size and user_version.",
            "GET",
            "/schema",
            Guard(Schema),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{DatabaseParameters}},
                    "table": { "type": "string", "description": "Only this table or view." },
                    "counts": { "type": "boolean", "description": "Count each table's rows. Default true; turn off for very large tables." }
                  },
                  "required": ["database"]
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "rows",
            "Pages through a table or view, with an optional filter and sort, and returns the columns, the rows, each row's rowid (pass it to update and delete), the total matching and whether more remain. Page with offset: the next offset is offset + the rows returned. Reads the live data, so pages can shift while the app writes.",
            "GET",
            "/rows",
            Guard(Rows),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{DatabaseParameters}},
                    "table": { "type": "string", "description": "The table or view." },
                    "columns": { "type": "array", "items": { "type": "string" }, "description": "Only these columns. Default all." },
                    "where": { "type": "string", "description": "A SQL condition without WHERE, e.g. \"status = @status and total > 10\"." },
                    "orderBy": { "type": "string", "description": "A SQL sort without ORDER BY, e.g. \"created desc\". Default rowid order." },
                    {{ParametersParameter}},
                    "limit": { "type": "integer", "description": "The most rows to return. Default 100." },
                    "offset": { "type": "integer", "description": "Rows to skip. Default 0." },
                    "count": { "type": "boolean", "description": "Count the rows matching. Default true." }
                  },
                  "required": ["database", "table"]
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "query",
            "Runs SQL on a read-only connection and returns every result set: columns, declared types and rows. Use it for SELECT, read-only PRAGMAs and EXPLAIN QUERY PLAN; anything that writes fails, so use execute for that. Several statements return several result sets.",
            "POST",
            "/query",
            Guard(Query),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{DatabaseParameters}},
                    "sql": { "type": "string", "description": "The SQL to run." },
                    {{ParametersParameter}},
                    "limit": { "type": "integer", "description": "The most rows per result set. Default 100." }
                  },
                  "required": ["database", "sql"]
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapStream(
            "statements",
            "Every statement the plugin ran, as it finishes: tool, database, SQL, duration, rows returned or changed, and error. The app's own statements are not included.",
            statements,
            ["tool", "database", "sql", "durationMs", "rowsAffected", "outcome", "error"]);

        builder.MapTool(
            "clear",
            "Empties the plugin's statement counts. Databases are not affected.",
            "POST",
            "/clear",
            _ =>
            {
                Interlocked.Exchange(ref statementCount, 0);
                Interlocked.Exchange(ref failureCount, 0);
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        if (options.ReadOnly)
            return;

        builder.MapTool(
            "execute",
            "Runs SQL that changes the database: INSERT, UPDATE, DELETE, CREATE, ALTER, DROP, writing PRAGMAs, or a script of several. By default the whole script runs in one transaction that waits for the app's locks and rolls back on any error; set transaction=false for statements SQLite won't run in one (VACUUM, changing journal_mode) or when the script has its own BEGIN/COMMIT. Returns rows changed, the last inserted rowid and any rows the SQL returned (RETURNING, PRAGMA). Changes the app's data.",
            "POST",
            "/execute",
            Guard(Execute),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{DatabaseParameters}},
                    "sql": { "type": "string", "description": "The SQL to run." },
                    {{ParametersParameter}},
                    "transaction": { "type": "boolean", "description": "Run it all in one transaction. Default true." },
                    "limit": { "type": "integer", "description": "The most rows per returned result set. Default 100." }
                  },
                  "required": ["database", "sql"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "insert",
            "Inserts one row (values) or several (rows) into a table, in one transaction, and returns the new rowids. Columns left out get their defaults. Changes the app's data.",
            "POST",
            "/insert",
            Guard(Insert),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{DatabaseParameters}},
                    "table": { "type": "string", "description": "The table." },
                    "values": { "type": "object", "description": "One row: column names to values, e.g. {\"name\": \"bob\", \"total\": 10}." },
                    "rows": { "type": "array", "items": { "type": "object" }, "description": "Several rows, each like values." },
                    "conflict": { "type": "string", "enum": ["abort", "ignore", "replace"], "description": "What a row that breaks a unique constraint does: fail everything (abort, the default), get skipped (ignore) or replace the existing row (replace)." }
                  },
                  "required": ["database", "table"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "update",
            "Changes columns of the row picked by rowId or key, and returns how many rows changed. Fails without changing anything when no row matches, or when several do and allowMany isn't set. Changes the app's data.",
            "POST",
            "/update",
            Guard(Update),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{DatabaseParameters}},
                    "table": { "type": "string", "description": "The table." },
                    "values": { "type": "object", "description": "Column names to their new values." },
                    {{KeyParameters}}
                  },
                  "required": ["database", "table", "values"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "delete",
            "Deletes the row picked by rowId or key. Fails without deleting anything when no row matches, or when several do and allowMany isn't set. Changes the app's data and can't be undone.",
            "POST",
            "/delete",
            Guard(Delete),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{DatabaseParameters}},
                    "table": { "type": "string", "description": "The table." },
                    {{KeyParameters}}
                  },
                  "required": ["database", "table"]
                }
                """),
            annotations: Tool.Destructive(Category));
    }

    SqliteStatus GetStatus()
    {
        string? version = null, library = null, error = null;
        try
        {
            using var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT sqlite_version()";
            version = command.ExecuteScalar() as string;
            library = SQLitePCL.raw.GetNativeLibraryName();
        }
        catch (Exception ex)
        {
            error = $"{Describe.Error(ex)} The plugin uses the app's SQLite provider: reference a SQLitePCLRaw bundle (sqlite-net-pcl, Microsoft.Data.Sqlite and Shiny.DocumentDb.Sqlite bring one) or call SQLitePCL.Batteries_V2.Init().";
        }

        return new SqliteStatus(
            error is null,
            version,
            library,
            error,
            databases.Folders.Select(f => new SqliteFolder(f.Name, f.Path, Directory.Exists(f.Path))).ToList(),
            options.Databases.Values.Select(d => d.Name).ToList(),
            options.ReadOnly,
            options.BusyTimeout.TotalMilliseconds,
            options.QueryTimeout.TotalMilliseconds,
            Volatile.Read(ref statementCount),
            Volatile.Read(ref failureCount));
    }

    DevFlowResponse Databases(DevFlowRequest request)
    {
        var folder = request.GetString("folder");
        if (folder is not null && !databases.Folders.Any(f => f.Name.Equals(folder, StringComparison.OrdinalIgnoreCase)))
            return DevFlowResponse.Error($"No folder named '{folder}'. Folders: {string.Join(", ", databases.Folders.Select(f => f.Name))}.", 404);

        return DevFlowResponse.Json(databases.Scan(folder, request.GetBool("anyExtension")));
    }

    DevFlowResponse Schema(DevFlowRequest request)
    {
        var (database, error) = ResolveDatabase(request);
        if (database is null)
            return error!;

        using var session = Open(database, write: false, request);
        var only = request.GetString("table");
        var counts = request.GetBool("counts", true);

        using var objects = session.Command("""
            SELECT type, name, tbl_name, sql FROM sqlite_master
            WHERE type IN ('table', 'view', 'trigger') AND (@only IS NULL OR name = @only COLLATE NOCASE OR (type = 'trigger' AND tbl_name = @only COLLATE NOCASE))
            ORDER BY type, name
            """);
        objects.Parameters.AddWithValue("@only", (object?)only ?? DBNull.Value);
        var found = new List<(string Type, string Name, string Table, string? Sql)>();
        using (var reader = objects.ExecuteReader())
        {
            while (reader.Read())
                found.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3)));
        }
        if (only is not null && !found.Any(o => o.Type != "trigger"))
            return DevFlowResponse.NotFound($"No table or view named '{only}' in {database.Name}.");

        var tables = found
            .Where(o => o.Type != "trigger")
            .Select(o =>
            {
                var shape = GetShape(session, o.Name, o.Type)!;
                long? rowCount = counts && o.Type == "table"
                    ? session.Scalar<long>($"SELECT COUNT(*) FROM {SqliteValues.Quote(o.Name)}")
                    : null;
                return new TableSchema(o.Name, o.Type, o.Sql, shape.Columns, GetIndexes(session, o.Name), GetForeignKeys(session, o.Name), rowCount, shape.RowIdName is not null);
            })
            .ToList();
        var triggers = found
            .Where(o => o.Type == "trigger")
            .Select(o => new TriggerSchema(o.Name, o.Table, o.Sql))
            .ToList();

        return DevFlowResponse.Json(new SchemaResult(
            database.Name,
            database.FullPath,
            session.Scalar<string>("SELECT sqlite_version()"),
            session.Scalar<string>("PRAGMA journal_mode"),
            session.Scalar<long>("PRAGMA page_size"),
            session.Scalar<long>("PRAGMA page_count"),
            session.Scalar<long>("PRAGMA freelist_count"),
            session.Scalar<long>("PRAGMA user_version"),
            session.Scalar<string>("PRAGMA encoding"),
            tables,
            triggers));
    }

    DevFlowResponse Rows(DevFlowRequest request)
    {
        var (database, error) = ResolveDatabase(request);
        if (database is null)
            return error!;
        if (request.GetString("table") is not { } tableName)
            return DevFlowResponse.Error("Pass the table in 'table'.");

        using var session = Open(database, write: false, request);
        var table = GetShape(session, tableName, null);
        if (table is null)
            return DevFlowResponse.NotFound($"No table or view named '{tableName}' in {database.Name}.");

        var requested = ReadColumns(request.GetParameter("columns"));
        var unknown = requested.Where(c => table.Column(c) is null).ToList();
        if (unknown.Count > 0)
            return UnknownColumns(table, unknown);

        var select = requested.Count == 0 ? "*" : string.Join(", ", requested.Select(c => SqliteValues.Quote(table.Column(c)!.Name)));
        var rowId = table.RowIdName;
        var where = request.GetString("where") is { } condition ? $" WHERE {condition}" : string.Empty;
        var orderBy = request.GetString("orderBy") is { } sort ? $" ORDER BY {sort}" : rowId is null ? string.Empty : $" ORDER BY {rowId}";
        var limit = RowLimit(request);
        var offset = Math.Max(0, request.GetInt("offset", 0));
        var parameters = SqliteValues.ParseJson(request.GetParameter("parameters"));

        var sql = $"SELECT {(rowId is null ? string.Empty : rowId + ", ")}{select} FROM {SqliteValues.Quote(table.Name)}{where}{orderBy} LIMIT {limit + 1} OFFSET {offset}";
        var started = Stopwatch.GetTimestamp();
        ResultSet page;
        using (var command = session.Command(sql))
        {
            SqliteValues.Bind(command, parameters);
            using var reader = command.ExecuteReader();
            page = SqliteValues.ReadAll(reader, limit, options.MaxValueLength, session.Token)[0];
        }

        long? total = null;
        if (request.GetBool("count", true))
        {
            using var count = session.Command($"SELECT COUNT(*) FROM {SqliteValues.Quote(table.Name)}{where}");
            SqliteValues.Bind(count, parameters);
            total = Convert.ToInt64(count.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        }

        var skip = rowId is null ? 0 : 1;
        return DevFlowResponse.Json(new RowsResult(
            database.Name,
            table.Name,
            page.Columns.Skip(skip).ToList(),
            page.Types.Skip(skip).ToList(),
            rowId is null ? null : page.Rows.Select(r => r[0] is long id ? id : (long?)null).ToList(),
            page.Rows.Select(r => r[skip..]).ToList(),
            offset,
            total,
            page.Truncated,
            page.ValuesTruncated,
            Describe.Milliseconds(Stopwatch.GetElapsedTime(started))));
    }

    DevFlowResponse Query(DevFlowRequest request)
    {
        var (database, error) = ResolveDatabase(request);
        if (database is null)
            return error!;
        if (request.GetString("sql") is not { } sql)
            return DevFlowResponse.Error("Pass the SQL in 'sql'.");

        var started = Stopwatch.GetTimestamp();
        try
        {
            using var session = Open(database, write: false, request);
            using var command = session.Command(sql);
            SqliteValues.Bind(command, SqliteValues.ParseJson(request.GetParameter("parameters")));
            using var reader = command.ExecuteReader();
            var sets = SqliteValues.ReadAll(reader, RowLimit(request), options.MaxValueLength, session.Token);
            var elapsed = Stopwatch.GetElapsedTime(started);
            Record("query", database, sql, elapsed, sets.Sum(s => s.Rows.Count), null, null);
            return DevFlowResponse.Json(new QueryResult(database.Name, sets, Describe.Milliseconds(elapsed)));
        }
        catch (Exception ex)
        {
            Record("query", database, sql, Stopwatch.GetElapsedTime(started), null, null, ex);
            throw;
        }
    }

    DevFlowResponse Execute(DevFlowRequest request)
    {
        var (database, error) = ResolveDatabase(request);
        if (database is null)
            return error!;
        if (request.GetString("sql") is not { } sql)
            return DevFlowResponse.Error("Pass the SQL in 'sql'.");

        var started = Stopwatch.GetTimestamp();
        try
        {
            using var session = Open(database, write: true, request);
            using var transaction = request.GetBool("transaction", true) ? session.Connection.BeginTransaction() : null;
            List<ResultSet> sets;
            int affected;
            using (var command = session.Command(sql, transaction))
            {
                SqliteValues.Bind(command, SqliteValues.ParseJson(request.GetParameter("parameters")));
                using var reader = command.ExecuteReader();
                sets = SqliteValues.ReadAll(reader, RowLimit(request), options.MaxValueLength, session.Token);
                reader.Close();
                affected = Math.Max(0, reader.RecordsAffected);
            }
            var lastRowId = session.Scalar<long>("SELECT last_insert_rowid()", transaction);
            transaction?.Commit();

            var elapsed = Stopwatch.GetElapsedTime(started);
            Record("execute", database, sql, elapsed, sets.Sum(s => s.Rows.Count), affected, null);
            return DevFlowResponse.Json(new WriteResult(database.Name, affected, lastRowId == 0 ? [] : [lastRowId], sets, Describe.Milliseconds(elapsed)));
        }
        catch (Exception ex)
        {
            Record("execute", database, sql, Stopwatch.GetElapsedTime(started), null, null, ex);
            throw;
        }
    }

    DevFlowResponse Insert(DevFlowRequest request)
    {
        var conflict = (request.GetString("conflict") ?? "abort").ToLowerInvariant();
        if (conflict is not ("abort" or "ignore" or "replace"))
            return DevFlowResponse.Error("conflict must be abort, ignore or replace.");

        var rows = new List<JsonElement>();
        if (SqliteValues.ParseJson(request.GetParameter("values")) is { ValueKind: JsonValueKind.Object } single)
            rows.Add(single);
        if (SqliteValues.ParseJson(request.GetParameter("rows")) is { ValueKind: JsonValueKind.Array } many)
            rows.AddRange(many.EnumerateArray());
        if (rows.Count == 0)
            return DevFlowResponse.Error("Pass one row as an object in 'values', or several in 'rows'.");
        if (rows.Any(r => r.ValueKind != JsonValueKind.Object))
            return DevFlowResponse.Error("Each row must be an object of column names to values.");

        var verb = conflict == "abort" ? "INSERT" : $"INSERT OR {conflict.ToUpperInvariant()}";
        return Write("insert", request, (session, transaction, table) =>
        {
            var unknown = rows.SelectMany(r => r.EnumerateObject()).Select(p => p.Name).Where(n => table.Column(n) is null).Distinct().ToList();
            if (unknown.Count > 0)
                return (UnknownColumns(table, unknown), 0, [], string.Empty);

            var affected = 0;
            var rowIds = new List<long>();
            var lastSql = string.Empty;
            foreach (var row in rows)
            {
                var properties = row.EnumerateObject().ToList();
                lastSql = properties.Count == 0
                    ? $"{verb} INTO {SqliteValues.Quote(table.Name)} DEFAULT VALUES"
                    : $"{verb} INTO {SqliteValues.Quote(table.Name)} ({string.Join(", ", properties.Select(p => SqliteValues.Quote(table.Column(p.Name)!.Name)))}) VALUES ({string.Join(", ", properties.Select((_, i) => $"@v{i}"))})";
                using var command = session.Command(lastSql, transaction);
                for (var i = 0; i < properties.Count; i++)
                    command.Parameters.AddWithValue($"@v{i}", SqliteValues.ToParameter(properties[i].Value));

                var changed = command.ExecuteNonQuery();
                affected += changed;
                if (changed > 0 && table.RowIdName is not null)
                    rowIds.Add(session.Scalar<long>("SELECT last_insert_rowid()", transaction));
            }
            return (null, affected, rowIds, rows.Count == 1 ? lastSql : $"{lastSql} (x{rows.Count})");
        });
    }

    DevFlowResponse Update(DevFlowRequest request)
    {
        if (SqliteValues.ParseJson(request.GetParameter("values")) is not { ValueKind: JsonValueKind.Object } values || !values.EnumerateObject().Any())
            return DevFlowResponse.Error("Pass the columns to change in 'values', e.g. {\"status\": \"sent\"}.");

        return Write("update", request, (session, transaction, table) =>
        {
            var properties = values.EnumerateObject().ToList();
            var unknown = properties.Where(p => table.Column(p.Name) is null).Select(p => p.Name).ToList();
            if (unknown.Count > 0)
                return (UnknownColumns(table, unknown), 0, [], string.Empty);

            using var command = session.Command(string.Empty, transaction);
            var (where, keyError) = KeyClause(request, table, command);
            if (where is null)
                return (keyError, 0, [], string.Empty);

            for (var i = 0; i < properties.Count; i++)
                command.Parameters.AddWithValue($"@v{i}", SqliteValues.ToParameter(properties[i].Value));
            command.CommandText = $"UPDATE {SqliteValues.Quote(table.Name)} SET {string.Join(", ", properties.Select((p, i) => $"{SqliteValues.Quote(table.Column(p.Name)!.Name)} = @v{i}"))} WHERE {where}";
            return Checked(request, command);
        });
    }

    DevFlowResponse Delete(DevFlowRequest request)
        => Write("delete", request, (session, transaction, table) =>
        {
            using var command = session.Command(string.Empty, transaction);
            var (where, keyError) = KeyClause(request, table, command);
            if (where is null)
                return (keyError, 0, [], string.Empty);

            command.CommandText = $"DELETE FROM {SqliteValues.Quote(table.Name)} WHERE {where}";
            return Checked(request, command);
        });

    /// <summary>Runs an update or delete, refusing to change no rows, or several without allowMany.</summary>
    static (DevFlowResponse?, int, List<long>, string) Checked(DevFlowRequest request, SqliteCommand command)
    {
        var affected = command.ExecuteNonQuery();
        if (affected == 0)
            return (DevFlowResponse.NotFound("No row matched; nothing changed."), 0, [], command.CommandText);
        if (affected > 1 && !request.GetBool("allowMany"))
            return (DevFlowResponse.Error($"The key matched {affected} rows; nothing changed. Narrow the key, or pass allowMany=true.", 409), 0, [], command.CommandText);
        return (null, affected, [], command.CommandText);
    }

    /// <summary>
    /// Runs a structured write in a transaction that is committed only when <paramref name="write"/> returns
    /// no error.
    /// </summary>
    DevFlowResponse Write(
        string tool,
        DevFlowRequest request,
        Func<SqliteSession, SqliteTransaction, TableShape, (DevFlowResponse? Error, int Affected, List<long> RowIds, string Sql)> write)
    {
        var (database, error) = ResolveDatabase(request);
        if (database is null)
            return error!;
        if (request.GetString("table") is not { } tableName)
            return DevFlowResponse.Error("Pass the table in 'table'.");

        var started = Stopwatch.GetTimestamp();
        var sql = tableName;
        try
        {
            using var session = Open(database, write: true, request);
            var table = GetShape(session, tableName, "table");
            if (table is null)
                return DevFlowResponse.NotFound($"No table named '{tableName}' in {database.Name}.");

            // BEGIN IMMEDIATE: waits for the app's write lock up front instead of failing halfway.
            using var transaction = session.Connection.BeginTransaction();
            var result = write(session, transaction, table);
            sql = result.Sql;
            if (result.Error is not null)
            {
                transaction.Rollback();
                Record(tool, database, sql, Stopwatch.GetElapsedTime(started), null, 0, null);
                return result.Error;
            }
            transaction.Commit();

            var elapsed = Stopwatch.GetElapsedTime(started);
            Record(tool, database, sql, elapsed, null, result.Affected, null);
            return DevFlowResponse.Json(new WriteResult(database.Name, result.Affected, result.RowIds, [], Describe.Milliseconds(elapsed)));
        }
        catch (Exception ex)
        {
            Record(tool, database, sql, Stopwatch.GetElapsedTime(started), null, null, ex);
            throw;
        }
    }

    /// <summary>The WHERE clause for rowId or key, with its parameters added to <paramref name="command"/>.</summary>
    static (string? Where, DevFlowResponse? Error) KeyClause(DevFlowRequest request, TableShape table, SqliteCommand command)
    {
        if (request.GetString("rowId") is { } rowIdText)
        {
            if (!long.TryParse(rowIdText, out var rowId))
                return (null, DevFlowResponse.Error("rowId must be an integer."));
            if (table.RowIdName is null)
                return (null, DevFlowResponse.Error($"{table.Name} has no rowid (it is WITHOUT ROWID, or columns hide it); pick the row with key instead.", 409));
            command.Parameters.AddWithValue("@rowid", rowId);
            return ($"{table.RowIdName} = @rowid", null);
        }

        if (SqliteValues.ParseJson(request.GetParameter("key")) is not { ValueKind: JsonValueKind.Object } key || !key.EnumerateObject().Any())
            return (null, DevFlowResponse.Error("Pick the row with rowId, or with key: an object of column values, e.g. {\"id\": 7}."));

        var properties = key.EnumerateObject().ToList();
        var unknown = properties.Where(p => table.Column(p.Name) is null).Select(p => p.Name).ToList();
        if (unknown.Count > 0)
            return (null, UnknownColumns(table, unknown));

        for (var i = 0; i < properties.Count; i++)
            command.Parameters.AddWithValue($"@k{i}", SqliteValues.ToParameter(properties[i].Value));
        // IS rather than =, so a null in the key matches NULL.
        return (string.Join(" AND ", properties.Select((p, i) => $"{SqliteValues.Quote(table.Column(p.Name)!.Name)} IS @k{i}")), null);
    }

    /// <summary>A table or view's columns and the name its rowid can be read by, or null when it doesn't exist.</summary>
    static TableShape? GetShape(SqliteSession session, string name, string? type)
    {
        using var lookup = session.Command("SELECT name, type FROM sqlite_master WHERE name = @name COLLATE NOCASE AND type IN ('table', 'view')");
        lookup.Parameters.AddWithValue("@name", name);
        string actualName, actualType;
        using (var reader = lookup.ExecuteReader())
        {
            if (!reader.Read())
                return null;
            actualName = reader.GetString(0);
            actualType = reader.GetString(1);
        }
        if (type is not null && actualType != type)
            return null;

        var columns = new List<ColumnSchema>();
        using (var info = session.Command("SELECT cid, name, type, \"notnull\", dflt_value, pk, hidden FROM pragma_table_xinfo(@name)"))
        {
            info.Parameters.AddWithValue("@name", actualName);
            using var reader = info.ExecuteReader();
            while (reader.Read())
            {
                columns.Add(new ColumnSchema(
                    reader.GetString(1),
                    reader.IsDBNull(2) || reader.GetString(2).Length == 0 ? null : reader.GetString(2),
                    reader.GetInt64(3) != 0,
                    reader.IsDBNull(4) ? null : reader.GetString(4),
                    (int)reader.GetInt64(5),
                    reader.GetInt64(6) switch { 1 => "hidden", 2 => "virtual", 3 => "stored", _ => null }));
            }
        }

        // A column can take the rowid's name; then the rowid is read by one of its other names, if any is free.
        var rowIdName = actualType == "table"
            ? RowIdNames
                .Where(n => !columns.Any(c => c.Name.Equals(n, StringComparison.OrdinalIgnoreCase)))
                .FirstOrDefault(n => HasRowId(session, actualName, n))
            : null;
        return new TableShape(actualName, actualType, columns, rowIdName);
    }

    /// <summary>False for a WITHOUT ROWID table.</summary>
    static bool HasRowId(SqliteSession session, string table, string rowIdName)
    {
        try
        {
            using var probe = session.Command($"SELECT {rowIdName} FROM {SqliteValues.Quote(table)} LIMIT 0");
            probe.ExecuteNonQuery();
            return true;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    static List<IndexSchema> GetIndexes(SqliteSession session, string table)
    {
        var indexes = new List<(string Name, bool Unique, string Origin, bool Partial)>();
        using (var list = session.Command("SELECT name, \"unique\", origin, partial FROM pragma_index_list(@table)"))
        {
            list.Parameters.AddWithValue("@table", table);
            using var reader = list.ExecuteReader();
            while (reader.Read())
                indexes.Add((reader.GetString(0), reader.GetInt64(1) != 0, reader.GetString(2), reader.GetInt64(3) != 0));
        }

        return indexes
            .Select(index =>
            {
                using var info = session.Command("SELECT name FROM pragma_index_info(@index) ORDER BY seqno");
                info.Parameters.AddWithValue("@index", index.Name);
                using var reader = info.ExecuteReader();
                var columns = new List<string?>();
                while (reader.Read())
                    columns.Add(reader.IsDBNull(0) ? null : reader.GetString(0));
                // origin: c = CREATE INDEX, u = UNIQUE constraint, pk = PRIMARY KEY.
                return new IndexSchema(index.Name, index.Unique, index.Origin, index.Partial, columns);
            })
            .ToList();
    }

    static List<ForeignKeySchema> GetForeignKeys(SqliteSession session, string table)
    {
        using var command = session.Command("SELECT \"table\", \"from\", \"to\", on_update, on_delete FROM pragma_foreign_key_list(@table) ORDER BY id, seq");
        command.Parameters.AddWithValue("@table", table);
        using var reader = command.ExecuteReader();
        var keys = new List<ForeignKeySchema>();
        while (reader.Read())
        {
            keys.Add(new ForeignKeySchema(
                reader.GetString(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4)));
        }
        return keys;
    }

    (DatabaseTarget? Database, DevFlowResponse? Error) ResolveDatabase(DevFlowRequest request)
    {
        var (target, error, status) = databases.Resolve(request.GetString("database"), request.GetString("password"));
        return target is null ? (null, DevFlowResponse.Error(error!, status)) : (target, null);
    }

    SqliteSession Open(DatabaseTarget database, bool write, DevFlowRequest request)
        => new(database, write, options, request.CancellationToken);

    int RowLimit(DevFlowRequest request) => Math.Clamp(request.GetInt("limit", options.DefaultRowLimit), 1, options.MaxRowLimit);

    static List<string> ReadColumns(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];
        // A GET caller may pass a JSON array or a comma-separated list.
        return text.TrimStart().StartsWith('[')
            ? JsonSerializer.Deserialize<List<string>>(text) ?? []
            : text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }

    static DevFlowResponse UnknownColumns(TableShape table, IEnumerable<string> unknown)
        => DevFlowResponse.Error($"{table.Name} has no column {string.Join(", ", unknown.Select(u => $"'{u}'"))}. Columns: {string.Join(", ", table.Columns.Select(c => c.Name))}.");

    void Record(string tool, DatabaseTarget database, string sql, TimeSpan elapsed, int? rows, int? affected, Exception? error)
    {
        Interlocked.Increment(ref statementCount);
        if (error is not null)
            Interlocked.Increment(ref failureCount);
        statements.Publish(new StatementEvent(
            tool,
            database.Name,
            sql.Length <= 2000 ? sql : sql[..2000] + "…",
            Describe.Milliseconds(elapsed),
            rows,
            affected,
            error is null ? "success" : "error",
            Describe.Error(error)));
    }

    /// <summary>Runs a handler off the agent's request thread, and turns SQLite failures into error responses.</summary>
    static Func<DevFlowRequest, Task<DevFlowResponse>> Guard(Func<DevFlowRequest, DevFlowResponse> handler)
        => request => Task.Run(() =>
        {
            try
            {
                return handler(request);
            }
            catch (SqliteException ex)
            {
                return SqliteError(ex);
            }
            catch (OperationCanceledException)
            {
                return DevFlowResponse.Error("The call was cancelled or ran past the query timeout.", 408);
            }
            catch (Exception ex) when (ex is JsonException or FormatException)
            {
                return DevFlowResponse.Error($"A parameter is not valid: {ex.Message}", 400, ex.GetType().Name);
            }
            catch (Exception ex)
            {
                return DevFlowResponse.Error(Describe.Error(ex)!, 500, ex.GetType().Name);
            }
        });

    static DevFlowResponse SqliteError(SqliteException ex) => ex.SqliteErrorCode switch
    {
        // SQLITE_BUSY, SQLITE_LOCKED
        5 or 6 => DevFlowResponse.Error($"{ex.Message} The app held its lock longer than the busy timeout; try again.", 409, "busy"),
        // SQLITE_READONLY
        8 => DevFlowResponse.Error($"{ex.Message} query, rows and schema use a read-only connection; use execute, insert, update or delete to change data.", 409, "readonly"),
        // SQLITE_INTERRUPT
        9 => DevFlowResponse.Error("The statement was interrupted: it ran past the query timeout or the caller disconnected.", 408, "interrupted"),
        // SQLITE_NOTADB: wrong key, or not a database
        26 => DevFlowResponse.Error($"{ex.Message} If it is a SQLCipher database, pass its key in 'password'.", 409, "notadb"),
        _ => DevFlowResponse.Error(ex.Message, 400, $"sqlite:{ex.SqliteErrorCode}")
    };
}

/// <summary>A table or view the structured tools work on.</summary>
sealed record TableShape(string Name, string Type, IReadOnlyList<ColumnSchema> Columns, string? RowIdName)
{
    // SQLite folds identifier case for ASCII only, as this does.
    public ColumnSchema? Column(string name) => Columns.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="ProviderAvailable">True when the app ships a SQLite provider the plugin can use.</param>
/// <param name="SqliteVersion">The SQLite library's version.</param>
/// <param name="NativeLibrary">The SQLitePCLRaw native library, e.g. e_sqlite3 or e_sqlcipher.</param>
/// <param name="ProviderError">Why no provider could be used.</param>
/// <param name="Folders">The folders searched for databases.</param>
/// <param name="RegisteredDatabases">Names the app gave databases with AddDatabase.</param>
/// <param name="ReadOnly">True when the write tools are not mapped.</param>
/// <param name="BusyTimeoutMs">How long a statement waits for the app's locks.</param>
/// <param name="QueryTimeoutMs">How long one call may run.</param>
/// <param name="StatementsRun">Statements the plugin ran, since it started or was cleared.</param>
/// <param name="Failures">How many of those failed.</param>
public sealed record SqliteStatus(
    bool ProviderAvailable,
    string? SqliteVersion,
    string? NativeLibrary,
    string? ProviderError,
    IReadOnlyList<SqliteFolder> Folders,
    IReadOnlyList<string> RegisteredDatabases,
    bool ReadOnly,
    double BusyTimeoutMs,
    double QueryTimeoutMs,
    int StatementsRun,
    int Failures);

/// <summary>A folder searched for databases.</summary>
public sealed record SqliteFolder(string Name, string Path, bool Exists);

/// <summary>Result of the <c>schema</c> tool.</summary>
public sealed record SchemaResult(
    string Database,
    string FullPath,
    string SqliteVersion,
    string JournalMode,
    long PageSize,
    long PageCount,
    long FreePages,
    long UserVersion,
    string Encoding,
    IReadOnlyList<TableSchema> Tables,
    IReadOnlyList<TriggerSchema> Triggers);

/// <summary>A table or view.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Type"><c>table</c> or <c>view</c>.</param>
/// <param name="Sql">Its CREATE statement.</param>
/// <param name="Columns">Its columns, including generated ones.</param>
/// <param name="Indexes">Its indexes, including those behind PRIMARY KEY and UNIQUE constraints.</param>
/// <param name="ForeignKeys">Its foreign keys, one entry per column.</param>
/// <param name="RowCount">How many rows it has, when counted.</param>
/// <param name="HasRowId">False for views, WITHOUT ROWID tables and tables whose columns hide the rowid.</param>
public sealed record TableSchema(
    string Name,
    string Type,
    string? Sql,
    IReadOnlyList<ColumnSchema> Columns,
    IReadOnlyList<IndexSchema> Indexes,
    IReadOnlyList<ForeignKeySchema> ForeignKeys,
    long? RowCount,
    bool HasRowId);

/// <summary>A column.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Type">Its declared type.</param>
/// <param name="NotNull">True when it is NOT NULL.</param>
/// <param name="Default">Its default, as SQL.</param>
/// <param name="PrimaryKey">Its position in the primary key, from 1, or 0.</param>
/// <param name="Generated"><c>virtual</c> or <c>stored</c> for a generated column, <c>hidden</c> for a virtual table's hidden column.</param>
public sealed record ColumnSchema(string Name, string? Type, bool NotNull, string? Default, int PrimaryKey, string? Generated);

/// <summary>An index.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Unique">True for a unique index.</param>
/// <param name="Origin"><c>c</c> for CREATE INDEX, <c>u</c> for a UNIQUE constraint, <c>pk</c> for the PRIMARY KEY.</param>
/// <param name="Partial">True when it has a WHERE clause.</param>
/// <param name="Columns">Its columns in order; null for an expression.</param>
public sealed record IndexSchema(string Name, bool Unique, string Origin, bool Partial, IReadOnlyList<string?> Columns);

/// <summary>One column of a foreign key.</summary>
public sealed record ForeignKeySchema(string Table, string From, string? To, string OnUpdate, string OnDelete);

/// <summary>A trigger.</summary>
public sealed record TriggerSchema(string Name, string Table, string? Sql);

/// <summary>Result of the <c>rows</c> tool.</summary>
/// <param name="Database">The database.</param>
/// <param name="Table">The table or view.</param>
/// <param name="Columns">Column names, in order.</param>
/// <param name="Types">Each column's declared type.</param>
/// <param name="RowIds">Each row's rowid, for update and delete; null for views and WITHOUT ROWID tables.</param>
/// <param name="Rows">Each row's values, in column order.</param>
/// <param name="Offset">Rows skipped.</param>
/// <param name="Total">How many rows match, when counted.</param>
/// <param name="Truncated">True when more rows follow; read again with offset + the rows returned.</param>
/// <param name="ValuesTruncated">True when some text or blob values were cut.</param>
/// <param name="DurationMs">How long the read took.</param>
public sealed record RowsResult(
    string Database,
    string Table,
    IReadOnlyList<string> Columns,
    IReadOnlyList<string?> Types,
    IReadOnlyList<long?>? RowIds,
    IReadOnlyList<object?[]> Rows,
    int Offset,
    long? Total,
    bool Truncated,
    bool ValuesTruncated,
    double DurationMs);

/// <summary>Result of the <c>query</c> tool.</summary>
public sealed record QueryResult(string Database, IReadOnlyList<ResultSet> ResultSets, double DurationMs);

/// <summary>Result of the write tools.</summary>
/// <param name="Database">The database.</param>
/// <param name="RowsAffected">Rows inserted, changed or deleted.</param>
/// <param name="RowIds">Rowids of inserted rows; for execute, the last one inserted on the connection.</param>
/// <param name="ResultSets">Rows the SQL returned (execute only).</param>
/// <param name="DurationMs">How long it took, including waiting for the app's locks.</param>
public sealed record WriteResult(string Database, int RowsAffected, IReadOnlyList<long> RowIds, IReadOnlyList<ResultSet> ResultSets, double DurationMs);

/// <summary>An event in the <c>statements</c> stream.</summary>
public sealed record StatementEvent(string Tool, string Database, string Sql, double DurationMs, int? Rows, int? RowsAffected, string Outcome, string? Error);
