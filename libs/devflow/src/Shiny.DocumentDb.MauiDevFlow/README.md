# Shiny.DocumentDb.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for [Shiny.DocumentDb](https://github.com/shinyorg/shinyplatform).
While a .NET MAUI app runs, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can see every
operation the app's document stores perform, list the collections in each store, and query and read any
collection as JSON.

```csharp
#if DEBUG
builder.Services.AddShinyDocumentDbDevFlow();
builder.AddMauiDevFlowAgent();
#endif
builder.Services.AddDocumentStore(o => o.DatabaseProvider = new SqliteDatabaseProvider($"Data Source={path}"));
```

The order does not matter. Nothing is added to the stores: the plugin listens to the `Shiny.DocumentDb`
`ActivitySource` and `Meter` every store already emits through, from when the DevFlow agent starts.

| Tool | |
|---|---|
| `status` | The default store and every keyed store, with provider, system and table; whether operations are being recorded and payloads captured; operations and failures |
| `collections` | Every collection (type name) in a store with its document count and table, read from the database |
| `query` | Documents from a collection as JSON: `where` in the string grammar (`"customer.name == 'bob' and total:number > 100"`), `orderBy`, `limit` (50, at most 500), `offset`. Returns the total, the documents and the SQL |
| `get` | One document by id |
| `remove` | Deletes one document (changes app data) |
| `clear_collection` | Deletes every document in a collection (changes app data) |
| `clear` | Empties the plugin's feed and counters |

Every tool except `status` and `clear` takes `store` to use a keyed store (`AddDocumentStore("audit", …)`);
omit it for the default store.

The `operations` stream has one event per store operation as it completes: operation (`insert`, `update`,
`get`, `query`, `query.to_list`, `query.count`, `remove`…), collection, store, system, duration, rows returned
or affected, outcome (`success`, `error`, `cancelled`), the error, and `fromDevFlow` for calls the plugin's own
tools made.

```bash
maui devflow extensions watch org.shiny.documentdb operations
maui devflow extensions call org.shiny.documentdb query '{"collection":"Order","where":"total:number > 100","limit":10}'
```

MCP tools: `ext_docdb_status`, `ext_docdb_collections`, `ext_docdb_query`, `ext_docdb_get`,
`ext_docdb_remove`, `ext_docdb_clear_collection`, `ext_docdb_clear`, `ext_docdb_operations_events`.

## Document payloads

Off by default. `AddShinyDocumentDbDevFlow(o => o.CapturePayloads = true)` adds the JSON of each document
written, and the id of each one removed, to its operation's event (cut to 4,096 characters,
`o.MaxPayloadLength`).

**This changes how the store writes.** It works by registering an `IDocumentInterceptor`, and the store
treats any per-document interceptor the same way: `BatchInsert` goes one document at a time instead of in
batches, and every single write runs in an implicit unit of work. Behaviour is the same, but timings are not
representative while it is on. The interceptor runs last, never changes a document and never cancels a write.

## Implementation notes

- The tools read collections through the schema-free JSON lane (`IDocumentStore.Collection(name)`), so they
  need no CLR types, work under AOT, and see any collection the database holds. Shiny.DocumentDb.Extensions.AI
  was not reused: its AI functions are built per collection named at registration time, with a schema, and add
  a Microsoft.Extensions.AI dependency, while these tools have to work on whatever collection an agent finds.
- `remove` and `clear_collection` go through the same lane. For a collection backed by a registered type,
  that means the app's interceptors, temporal history and spatial, vector and blob sidecar cleanup do not run
  for them.

## What the plugin can't see

| Gap | Upstream fix (Shiny.DocumentDb) |
|---|---|
| There is no API to list collections. `collections` opens its own connection through the store's `IDatabaseProvider`, lists tables with `BuildListTablesSql()` and groups each one by `TypeName`. A store on SQLite `:memory:` therefore shows nothing (a second connection is a different database), and non-relational providers are not supported. | A list-collections-and-counts API on `IDocumentStore` or `IDocumentMaintenance`, run on the store's own connection. |
| Fluent queries tag their spans with the CLR type name (`typeof(T).Name`), not the stored collection name. JSON-lane queries (`Collection("notes").Query()…`) report `JsonObject`, and a type mapped to a different type name reports the CLR name. | Tag `db.collection.name` with the resolved type name, as single-document operations already do. |
| Only operations that complete after the agent starts are recorded; startup seeding and migrations usually run before it. | None needed; start the agent earlier, or the plugin could listen from registration if that trade-off is wanted. |
| Streamed queries (`QueryStream`, `ToAsyncEnumerable`) are recorded without a row count: the store records it on the metric from the iterator, outside the span's async flow. | Add the row count to the span as a tag (`db.response.returned_rows`) as well as the metric. |
| The only multi-store discovery is the service collection: stores built by a tenant store manager, or created with `new DocumentStore(…)`, are recorded in the feed but not listed by `status` or reachable by the tools. | A store registry or naming hook for tenant and ad hoc stores. |
