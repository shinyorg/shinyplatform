# Shiny.Sqlite.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for an app's SQLite databases. While a .NET MAUI
app runs, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can find its databases, read the
schema, page through tables, and select, insert, update and delete, against the live file and without
locking the app out.

```csharp
#if DEBUG
builder.Services.AddShinySqliteDevFlow();
builder.AddMauiDevFlowAgent();
#endif
```

It works with any library that stores data in SQLite: sqlite-net, Microsoft.Data.Sqlite, EF Core,
Shiny.DocumentDb.Sqlite, or your own.

## Finding databases

`databases` searches the app's `appData`, `cache`, `documents` (iOS) and `temp` folders, the same ones
[Shiny.FileSystem.MauiDevFlow](../Shiny.FileSystem.MauiDevFlow) uses, for files ending in `.db`,
`.sqlite`, `.sqlite3` or `.db3` that start with the SQLite header. So a LiteDB or Realm `.db` file isn't
listed, and neither are `-wal`, `-shm` and `-journal` files. `anyExtension=true` checks every file's
header. Name a database that lives elsewhere, or give one a short name:

```csharp
builder.Services.AddShinySqliteDevFlow(o => o
    .AddDatabase("main", Path.Combine(FileSystem.AppDataDirectory, "main.db3"))
    .AddDatabase("vault", vaultPath, password: "…"));   // SQLCipher, with a SQLCipher provider
```

Tools take the database by its `name` from `databases` (e.g. `appData/app.db`), by a registered name, or
by file name when only one database has it.

## Tools

| Tool | |
|---|---|
| `status` | The SQLite provider and version in use, folders, registered databases, timeouts, statements run and failed. Call it first |
| `databases` | The app's databases with size, WAL size and whether a rollback journal exists |
| `schema` | Tables and views with columns (generated ones included), indexes, foreign keys, row counts and SQL; triggers; journal mode, page size, `user_version` |
| `rows` | Pages through a table or view with `where`, `orderBy`, `parameters`, `limit` and `offset`; returns each row's rowid and the total |
| `query` | Any SQL on a **read-only** connection; every result set |
| `execute` | SQL that writes: DML, DDL, writing PRAGMAs, scripts. One transaction by default, rolled back on error (changes app state) |
| `insert` | One row (`values`) or many (`rows`), with `conflict` abort/ignore/replace; returns the new rowids (changes app state) |
| `update` | Changes the row picked by `rowId` or `key` (changes app state) |
| `delete` | Deletes the row picked by `rowId` or `key` (changes app state) |
| `clear` | Resets the statement counts |

The `statements` stream has one event per statement the plugin ran: tool, database, SQL, duration, rows
returned or changed, and error.

```bash
maui devflow extensions call org.shiny.sqlite databases
maui devflow extensions call org.shiny.sqlite schema '{"database":"appData/app.db"}'
maui devflow extensions call org.shiny.sqlite rows '{"database":"app.db","table":"orders","where":"total > @min","parameters":{"min":100}}'
maui devflow extensions call org.shiny.sqlite query '{"database":"app.db","sql":"SELECT tier, COUNT(*) FROM customers GROUP BY tier"}'
maui devflow extensions call org.shiny.sqlite update '{"database":"app.db","table":"orders","rowId":7,"values":{"status":"sent"}}'
maui devflow extensions watch org.shiny.sqlite statements
```

MCP tools: `ext_sqlite_status`, `ext_sqlite_databases`, `ext_sqlite_schema`, `ext_sqlite_rows`,
`ext_sqlite_query`, `ext_sqlite_execute`, `ext_sqlite_insert`, `ext_sqlite_update`, `ext_sqlite_delete`,
`ext_sqlite_clear`, `ext_sqlite_statements_events`.

### Values

Parameters are an object bound by name (`{"id": 7}` fills `@id`, `$id` or `:id`) or an array bound in
order to `?1`, `?2`…. Strings are TEXT, integers INTEGER, other numbers REAL, booleans 1 or 0, and
`{"$base64": "…"}` is a BLOB. Results use the same shape for BLOBs, with `length` and `truncated` added,
so one that wasn't cut can be written back as-is. Text over 4096 characters and blobs over 4096 bytes are
cut in results, and the result says so.

### Picking a row

`update` and `delete` take the row's `rowId` (from `rows`) or a `key` of column values, ANDed, where null
matches NULL. They change nothing and fail when no row matches (404), or when several do unless
`allowMany` is set (409). To change a row only if the app hasn't changed it since you read it, put its old
values in the key:

```json
{"database": "app.db", "table": "orders", "key": {"id": 7, "status": "pending"}, "values": {"status": "sent"}}
```

## Working alongside the app

The plugin opens the database with the app still using it, so:

- **Same SQLite library.** The plugin has no native SQLite of its own. It references
  `Microsoft.Data.Sqlite.Core` and uses the SQLitePCLRaw provider the app already ships and initialized
  (e_sqlite3, SQLCipher…). Two SQLite libraries in one process don't see each other's POSIX locks, and
  closing a connection in one can drop the other's locks and corrupt the file; one library rules that out.
  `status` reports the provider, or why there is none.
- **A connection per call.** Each tool call opens its own unpooled connection and closes it before
  returning. Nothing is held between calls: no lock, no read transaction, no open file. If the app deletes
  and recreates its database, the next call sees the new file.
- **Short, waiting writes.** Writes run in a `BEGIN IMMEDIATE` transaction that waits up to `BusyTimeout`
  (5 s) for the app's write lock instead of failing, and holds it only for the statement. If the app holds
  its lock longer, the call fails with 409 `busy` and changes nothing; try again.
- **Read-only reads.** `schema`, `rows` and `query` use a read-only connection, so a `where` or `query`
  can't change data, even by mistake.
- **WAL is best.** In WAL mode (`schema` shows `journalMode`) the app keeps reading while the plugin
  writes, and the plugin reads while the app writes. In rollback-journal mode, readers and the writer take
  turns. Either way each wait is one statement long. The plugin never changes the journal mode;
  `execute` with `PRAGMA journal_mode=WAL` and `transaction=false` does, if you want it.
- **Bounded.** A call runs for at most `QueryTimeout` (20 s), and a caller disconnecting stops it; the
  statement is interrupted inside SQLite.
- **Opens, never creates.** A mistyped path is a 404, not a new empty database.

This is not SQLite's `cache=shared` mode. Shared cache only links connections that opt in within one
process, and swaps file locks for table locks, which would make the app's own connections wait on the
plugin more, not less.

The app's own statements aren't in the `statements` stream: SQLite has no hook a second connection can
watch. Use the library's plugin for that (for example Shiny.DocumentDb.MauiDevFlow).

## Options

| Option | Default | |
|---|---|---|
| `AddFolder(name, path)` / `RemoveFolder(name)` | | Folders searched for databases |
| `AddDatabase(name, path, password)` | | A database by name, anywhere, with an optional SQLCipher key |
| `Extensions` | `.db .sqlite .sqlite3 .db3` | Extensions searched |
| `SearchDepth` | 12 | Directory levels searched below each folder |
| `BusyTimeout` | 5 s | How long a statement waits for the app's lock |
| `QueryTimeout` | 20 s | How long a call may run |
| `ConfigureConnection` | | Runs on each connection: collations, functions, key pragmas |
| `ReadOnly` | `false` | Map only `status`, `databases`, `schema`, `rows`, `query` and `clear` |
| `DefaultRowLimit` / `MaxRowLimit` | 100 / 1000 | Rows per result |
| `MaxValueLength` | 4096 | Characters or bytes of one value in results |
| `Capacity` | 500 | Statement events kept |
