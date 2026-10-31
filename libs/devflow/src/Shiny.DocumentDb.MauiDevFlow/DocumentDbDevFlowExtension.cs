using System.Data.Common;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.DocumentDb.Diagnostics;
using Shiny.MauiDevFlow;

namespace Shiny.DocumentDb.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.DocumentDb. Registered by
/// <see cref="DocumentDbDevFlowServiceCollectionExtensions.AddShinyDocumentDbDevFlow"/>.
/// </summary>
public sealed class DocumentDbDevFlowExtension(DocumentDbDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.DocumentDb: a live feed of every document store operation with its collection, duration, rows and outcome; the collections in each store with document counts; and JSON queries and reads of any collection.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.documentdb";

    /// <summary>The name the tools use for the store registered without a key.</summary>
    public const string DefaultStoreName = "default";

    const string Category = "documentdb";

    const string StoreParameter = """
        "store": { "type": "string", "description": "A keyed store's name, as listed by status. Omit for the default store." }
        """;

    /// <summary>Tools are published to MCP as <c>ext_docdb_*</c>.</summary>
    public override string? ToolPrefix => "docdb";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "The document stores registered in the app (the default store and any keyed ones) with their database provider and table, whether the plugin is recording operations, whether document payloads are captured, and how many operations ran and failed. Call this first.",
            "GET",
            "/status",
            Tool.Sync(_ => GetStatus()),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "collections",
            "Every collection in a store with its document count and the table that holds it, read from the database itself, so collections the app has not touched since starting are included. Use the collection names with query, get, remove and clear_collection.",
            "GET",
            "/collections",
            async request =>
            {
                var (store, name, error) = ResolveStore(request);
                if (error is not null)
                    return error;
                try
                {
                    return DevFlowResponse.Json(await ListCollections(store!, name, request.CancellationToken).ConfigureAwait(false));
                }
                catch (Exception ex) when (ex is NotSupportedException or DbException)
                {
                    return DevFlowResponse.Error($"Collections could not be listed: {ex.Message}", 409, ex.GetType().Name);
                }
            },
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{StoreParameter}}
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "query",
            "Reads documents from a collection as JSON, with an optional filter, sort and paging. The filter uses Shiny.DocumentDb's string grammar: dot-separated paths, ==, !=, >, >=, <, <=, and, or, not, and quoted strings, e.g. \"customer.name == 'bob' and total:number > 100\" (a :number, :int, :bool or :date suffix types a path where the stored JSON is ambiguous). Returns the matching total, the documents and the SQL that ran.",
            "GET",
            "/query",
            Query,
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    "collection": { "type": "string", "description": "The collection (type name) to read, as listed by collections." },
                    "where": { "type": "string", "description": "Filter in the string grammar. Omit for every document." },
                    "orderBy": { "type": "string", "description": "Comma-separated paths, each optionally followed by desc, e.g. \"total:number desc, name\"." },
                    "limit": { "type": "integer", "description": "How many documents to return. Default 50, at most 500." },
                    "offset": { "type": "integer", "description": "How many matching documents to skip." },
                    {{StoreParameter}}
                  },
                  "required": ["collection"]
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "get",
            "Reads one document by id as JSON. Pass the id exactly as it appears in the document; ids compare as text.",
            "GET",
            "/get",
            async request =>
            {
                var (collection, _, error) = Target(request);
                if (error is not null)
                    return error;
                var id = request.GetString("id");
                if (id is null)
                    return DevFlowResponse.Error("id is required.");

                using var _ = DocumentDbDevFlowRecorder.ToolScope();
                var document = await collection!.Get(id, request.CancellationToken).ConfigureAwait(false);
                return document is null
                    ? DevFlowResponse.NotFound($"No document {id} in {collection.Name}.")
                    : DevFlowResponse.Json(document);
            },
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    "collection": { "type": "string", "description": "The collection (type name)." },
                    "id": { "type": "string", "description": "The document id." },
                    {{StoreParameter}}
                  },
                  "required": ["collection", "id"]
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "remove",
            "Deletes one document from the app's database by id. This changes the app's data. It goes through the schema-free JSON lane, so the app's interceptors, temporal history and sidecar cleanup do not run for it.",
            "POST",
            "/remove",
            async request =>
            {
                var (collection, _, error) = Target(request);
                if (error is not null)
                    return error;
                var id = request.GetString("id");
                if (id is null)
                    return DevFlowResponse.Error("id is required.");

                using var _ = DocumentDbDevFlowRecorder.ToolScope();
                var removed = await collection!.Remove(id, request.CancellationToken).ConfigureAwait(false);
                return removed
                    ? DevFlowResponse.Ok($"Removed {id} from {collection.Name}")
                    : DevFlowResponse.NotFound($"No document {id} in {collection.Name}.");
            },
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    "collection": { "type": "string", "description": "The collection (type name)." },
                    "id": { "type": "string", "description": "The document id." },
                    {{StoreParameter}}
                  },
                  "required": ["collection", "id"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear_collection",
            "Deletes every document in one collection of the app's database and returns how many were removed. This changes the app's data and cannot be undone. It goes through the schema-free JSON lane, so the app's interceptors, temporal history and sidecar cleanup do not run for it.",
            "POST",
            "/clear-collection",
            async request =>
            {
                var (collection, _, error) = Target(request);
                if (error is not null)
                    return error;

                using var _ = DocumentDbDevFlowRecorder.ToolScope();
                var removed = await collection!.Clear(request.CancellationToken).ConfigureAwait(false);
                return DevFlowResponse.Json(new { collection = collection.Name, removed });
            },
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    "collection": { "type": "string", "description": "The collection (type name) to empty." },
                    {{StoreParameter}}
                  },
                  "required": ["collection"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's operations feed and counters. The database is not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "operations",
            "Every document store operation as it completes: operation, collection, store, duration, rows returned or affected, outcome and error, whether a plugin tool made it, and the documents written when payload capture is on.",
            recorder.Events,
            ["operation", "collection", "durationMs", "rows", "outcome", "error"]);
    }

    /// <inheritdoc />
    protected override Task StartAsync(IDevFlowExtensionContext context, CancellationToken cancellationToken)
    {
        recorder.Start();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override Task StopAsync(CancellationToken cancellationToken)
    {
        recorder.Stop();
        return Task.CompletedTask;
    }

    internal DocumentDbStatus GetStatus()
    {
        var stores = new List<StoreInfo>();
        if (recorder.HasDefaultStore)
            stores.Add(DescribeStore(DefaultStoreName, () => services.GetService<IDocumentStore>(), services.GetService<DocumentStoreOptions>()));
        foreach (var name in recorder.GetKeyedStoreNames())
            stores.Add(DescribeStore(name, () => services.GetKeyedService<IDocumentStore>(name), null));

        return new DocumentDbStatus(
            stores,
            recorder.Listening,
            recorder.Options.CapturePayloads,
            recorder.OperationCount,
            recorder.ErrorCount,
            recorder.Events.LastSequence);
    }

    async Task<DevFlowResponse> Query(DevFlowRequest request)
    {
        var (collection, storeName, error) = Target(request);
        if (error is not null)
            return error;

        var limit = Math.Clamp(request.GetInt("limit", recorder.Options.DefaultQueryLimit), 1, recorder.Options.MaxQueryLimit);
        var offset = Math.Max(0, request.GetInt("offset", 0));
        var where = request.GetString("where");
        var orderBy = request.GetString("orderBy");

        using var _ = DocumentDbDevFlowRecorder.ToolScope();
        try
        {
            var query = collection!.Query();
            if (where is not null)
                query = query.Where(where);
            var total = await query.Count(request.CancellationToken).ConfigureAwait(false);

            if (orderBy is not null)
                query = query.OrderBy(orderBy);
            query = query.Paginate(offset, limit);
            var documents = await query.ToList(request.CancellationToken).ConfigureAwait(false);

            return DevFlowResponse.Json(new QueryResult(
                storeName,
                collection.Name,
                total,
                offset,
                documents.Count,
                documents,
                SafeSql(query)));
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException or NotSupportedException)
        {
            // A filter the grammar rejects is the caller's mistake; say why rather than failing the call.
            return DevFlowResponse.Error($"The query was rejected: {ex.Message}", 400, ex.GetType().Name);
        }
    }

    async Task<IReadOnlyList<CollectionInfo>> ListCollections(IDocumentStore store, string storeName, CancellationToken cancellationToken)
    {
        if (store is not DocumentStore relational)
            throw new NotSupportedException($"Listing collections needs a relational store; this one is {store.GetType().Name}.");

        // There is no public API for this yet, so read the database the way the store's own ClearAll does:
        // list the tables, then group each one's rows by TypeName. A table without a TypeName column is not a
        // document table and is skipped.
        var provider = relational.DatabaseProvider;
        await using var connection = provider.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await provider.InitializeConnectionAsync(connection, cancellationToken).ConfigureAwait(false);

        var tables = new List<string>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = provider.BuildListTablesSql();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                tables.Add(reader.GetString(0));
        }

        var history = tables.Select(provider.HistoryTableName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var collections = new List<CollectionInfo>();
        foreach (var table in tables.Where(t => !history.Contains(t)).Order(StringComparer.Ordinal))
        {
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = $"SELECT TypeName, COUNT(*) FROM {provider.QuoteTable(table)} GROUP BY TypeName ORDER BY TypeName";
                await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    collections.Add(new CollectionInfo(storeName, reader.GetString(0), table, Convert.ToInt64(reader.GetValue(1))));
            }
            catch (DbException)
            {
                // Not a document table (a sidecar, a full-text shadow table, the app's own table).
            }
        }
        return collections;
    }

    (IDocumentStore? Store, string Name, DevFlowResponse? Error) ResolveStore(DevFlowRequest request)
    {
        var name = request.GetString("store");
        var keyed = name is not null && !name.Equals(DefaultStoreName, StringComparison.OrdinalIgnoreCase);
        try
        {
            var store = keyed
                ? services.GetKeyedService<IDocumentStore>(name)
                : services.GetService<IDocumentStore>();
            if (store is null)
            {
                return (null, name ?? DefaultStoreName, DevFlowResponse.Error(
                    keyed
                        ? $"No document store is registered with the key '{name}'. The status tool lists the stores."
                        : "No default document store is registered. Pass store to use a keyed one; the status tool lists them.",
                    409));
            }
            return (store, keyed ? name! : DefaultStoreName, null);
        }
        catch (Exception ex)
        {
            return (null, name ?? DefaultStoreName, DevFlowResponse.Error($"The document store could not be created: {ex.Message}", 409, ex.GetType().Name));
        }
    }

    (IJsonDocumentCollection? Collection, string Store, DevFlowResponse? Error) Target(DevFlowRequest request)
    {
        var (store, storeName, error) = ResolveStore(request);
        if (error is not null)
            return (null, storeName, error);

        var name = request.GetString("collection");
        if (name is null)
            return (null, storeName, DevFlowResponse.Error("collection is required. The collections tool lists them."));

        try
        {
            return (store!.Collection(name), storeName, null);
        }
        catch (ArgumentException ex)
        {
            return (null, storeName, DevFlowResponse.Error($"'{name}' is not a valid collection name: {ex.Message}"));
        }
    }

    StoreInfo DescribeStore(string name, Func<IDocumentStore?> resolve, DocumentStoreOptions? options)
    {
        try
        {
            var store = resolve();
            var provider = (store as DocumentStore)?.DatabaseProvider;
            return new StoreInfo(
                name,
                store is null ? null : Describe.TypeName(store.GetType()),
                provider is null ? null : Describe.TypeName(provider.GetType()),
                provider is null ? null : OperationTracker.SystemName(provider),
                options?.TableName,
                options?.Mappings.MappedNames.Order(StringComparer.Ordinal).ToList(),
                null);
        }
        catch (Exception ex)
        {
            return new StoreInfo(name, null, null, null, null, null, Describe.Error(ex));
        }
    }

    static string? SafeSql(IJsonDocumentQuery query)
    {
        try
        {
            return query.ToQueryString().ToString();
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>Result of the <c>status</c> tool.</summary>
public sealed record DocumentDbStatus(
    IReadOnlyList<StoreInfo> Stores,
    bool Recording,
    bool CapturingPayloads,
    int Operations,
    int Errors,
    long EventsPublished);

/// <summary>A document store registered in the app.</summary>
/// <param name="Name"><c>default</c>, or the key of a keyed store.</param>
/// <param name="Implementation">The store type.</param>
/// <param name="Provider">The database provider type.</param>
/// <param name="System">The provider as operations report it, e.g. <c>sqlite</c>.</param>
/// <param name="Table">The shared document table, for the default store.</param>
/// <param name="MappedTables">Tables mapped to their own types, for the default store.</param>
/// <param name="Error">Why the store could not be created, if it failed.</param>
public sealed record StoreInfo(
    string Name,
    string? Implementation,
    string? Provider,
    string? System,
    string? Table,
    IReadOnlyList<string>? MappedTables,
    string? Error);

/// <summary>A collection in a store, from the <c>collections</c> tool.</summary>
public sealed record CollectionInfo(string Store, string Collection, string Table, long Documents);

/// <summary>Result of the <c>query</c> tool.</summary>
public sealed record QueryResult(
    string Store,
    string Collection,
    long Total,
    int Offset,
    int Returned,
    IReadOnlyList<JsonObject> Documents,
    string? Sql);
