using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.DocumentDb.MauiDevFlow;

/// <summary>
/// Records the operations every document store in the app performs. A singleton from app startup; it listens
/// to the stores' built-in <see cref="ActivitySource"/> and <see cref="Meter"/> (both named
/// <c>Shiny.DocumentDb</c>) while the DevFlow agent runs.
/// </summary>
public sealed class DocumentDbDevFlowRecorder
{
    /// <summary>The name of the stores' <see cref="ActivitySource"/> and <see cref="Meter"/>.</summary>
    public const string SourceName = "Shiny.DocumentDb";

    const string RowsProperty = "devflow.rows";
    const string OutcomeProperty = "devflow.outcome";
    const string DocumentsProperty = "devflow.documents";

    static readonly AsyncLocal<bool> runningTool = new();

    readonly IServiceCollection services;
    readonly object gate = new();
    ActivityListener? activityListener;
    MeterListener? meterListener;
    int operations;
    int errors;

    internal DocumentDbDevFlowRecorder(IServiceCollection services, DocumentDbDevFlowOptions options)
    {
        this.services = services;
        Options = options;
        Events = new DevFlowEventStream<OperationEvent>(options.Capacity);
    }

    internal DocumentDbDevFlowOptions Options { get; }

    /// <summary>Every store operation, oldest first.</summary>
    public DevFlowEventStream<OperationEvent> Events { get; }

    internal bool Listening
    {
        get { lock (gate) return activityListener is not null; }
    }

    internal int OperationCount => Volatile.Read(ref operations);

    internal int ErrorCount => Volatile.Read(ref errors);

    /// <summary>Starts listening to the stores' spans and metrics. Called when the DevFlow agent starts.</summary>
    internal void Start()
    {
        lock (gate)
        {
            if (activityListener is not null)
                return;

            activityListener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == SourceName,
                // The stores only create spans when someone asks for them; this is the asking.
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
                ActivityStopped = OnActivityStopped
            };
            ActivitySource.AddActivityListener(activityListener);

            meterListener = new MeterListener
            {
                InstrumentPublished = (instrument, listener) =>
                {
                    if (instrument.Meter.Name == SourceName
                        && instrument.Name is "db.client.operation.duration" or "db.client.response.returned_rows")
                        listener.EnableMeasurementEvents(instrument);
                }
            };
            meterListener.SetMeasurementEventCallback<double>(OnDuration);
            meterListener.SetMeasurementEventCallback<long>(OnRows);
            meterListener.Start();
        }
    }

    /// <summary>Stops listening. Called when the DevFlow agent stops.</summary>
    internal void Stop()
    {
        lock (gate)
        {
            activityListener?.Dispose();
            activityListener = null;
            meterListener?.Dispose();
            meterListener = null;
        }
    }

    internal void Clear()
    {
        Interlocked.Exchange(ref operations, 0);
        Interlocked.Exchange(ref errors, 0);
        Events.Clear();
    }

    /// <summary>
    /// Marks store calls made by the plugin's own tools, so their events say so. Dispose to end.
    /// </summary>
    internal static IDisposable ToolScope()
    {
        runningTool.Value = true;
        return new ToolScopeEnd();
    }

    /// <summary>Records a document written or removed, when payload capture is on.</summary>
    internal void Written(DocumentWriteContext context)
    {
        try
        {
            var document = new WrittenDocument(
                context.Operation.ToString().ToLowerInvariant(),
                context.Id?.ToString(),
                Cut(context.GetJson()));

            // The write runs inside the store's span for the operation, so the document joins that
            // operation's event. Without a span (nothing listening yet) it is published on its own.
            if (Activity.Current is { } activity && activity.Source.Name == SourceName)
            {
                lock (activity)
                {
                    if (activity.GetCustomProperty(DocumentsProperty) is not List<WrittenDocument> list)
                    {
                        list = [];
                        activity.SetCustomProperty(DocumentsProperty, list);
                    }
                    list.Add(document);
                }
                return;
            }

            Events.Publish(new OperationEvent(
                document.Operation,
                context.TypeName,
                null,
                null,
                null,
                null,
                "success",
                null,
                runningTool.Value,
                [document]));
        }
        catch
        {
            // A recorder failure must never fail the app's write.
        }
    }

    /// <summary>
    /// Document stores the app registered: the default one and every keyed one. The collection is read when
    /// asked, so stores registered after this plugin are included.
    /// </summary>
    internal IReadOnlyList<string> GetKeyedStoreNames() => services
        .Where(d => d.ServiceType == typeof(IDocumentStore) && d.IsKeyedService && d.ServiceKey is string)
        .Select(d => (string)d.ServiceKey!)
        .Distinct()
        .ToList();

    internal bool HasDefaultStore => services.Any(d => d.ServiceType == typeof(IDocumentStore) && !d.IsKeyedService);

    void OnActivityStopped(Activity activity)
    {
        try
        {
            var operation = activity.GetTagItem("db.operation.name") as string
                ?? activity.OperationName;
            var collection = activity.GetTagItem("db.collection.name") as string
                ?? activity.GetTagItem("messaging.message.type") as string;

            var outcome = activity.GetCustomProperty(OutcomeProperty) as string
                ?? (activity.Status == ActivityStatusCode.Error ? "error" : "success");
            var error = outcome == "success" ? null : ErrorOf(activity);

            Interlocked.Increment(ref operations);
            if (outcome == "error")
                Interlocked.Increment(ref errors);

            List<WrittenDocument>? documents;
            lock (activity)
                documents = activity.GetCustomProperty(DocumentsProperty) is List<WrittenDocument> list ? [.. list] : null;

            Events.Publish(new OperationEvent(
                operation,
                collection,
                activity.GetTagItem("db.namespace") as string,
                activity.GetTagItem("db.system.name") as string,
                Describe.Milliseconds(activity.Duration),
                activity.GetCustomProperty(RowsProperty) as long?,
                outcome,
                error,
                runningTool.Value,
                documents));
        }
        catch
        {
            // Never throw into the store.
        }
    }

    // Metrics are recorded inside the operation's span, so they are attached to it and published with it.
    static void OnDuration(Instrument instrument, double measurement, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
    {
        if (CurrentSpan(tags) is not { } activity)
            return;
        foreach (var tag in tags)
        {
            if (tag.Key == "outcome" && tag.Value is string outcome)
                activity.SetCustomProperty(OutcomeProperty, outcome);
        }
    }

    static void OnRows(Instrument instrument, long measurement, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
    {
        if (instrument.Name == "db.client.response.returned_rows" && CurrentSpan(tags) is { } activity)
            activity.SetCustomProperty(RowsProperty, (long?)measurement);
    }

    /// <summary>The store span the measurement belongs to, when it is the current activity.</summary>
    static Activity? CurrentSpan(ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        if (Activity.Current is not { } activity || activity.Source.Name != SourceName)
            return null;

        foreach (var tag in tags)
        {
            if (tag.Key == "db.operation.name" && !Equals(tag.Value, activity.GetTagItem("db.operation.name")))
                return null;
            if (tag.Key == "db.collection.name" && !Equals(tag.Value, activity.GetTagItem("db.collection.name")))
                return null;
        }
        return activity;
    }

    static string? ErrorOf(Activity activity)
    {
        string? type = null;
        foreach (var evt in activity.Events)
        {
            if (evt.Name != "exception")
                continue;
            foreach (var tag in evt.Tags)
            {
                if (tag.Key == "exception.type" && tag.Value is string name)
                    type = name[(name.LastIndexOf('.') + 1)..];
            }
        }
        var message = activity.StatusDescription;
        if (type is null)
            return message;
        return message is null ? type : $"{type}: {message}";
    }

    string? Cut(string? json)
    {
        if (json is null || json.Length <= Options.MaxPayloadLength)
            return json;
        return json[..Options.MaxPayloadLength] + "…";
    }

    sealed class ToolScopeEnd : IDisposable
    {
        public void Dispose() => runningTool.Value = false;
    }
}

/// <summary>One document store operation.</summary>
/// <param name="Operation">What the store did, as the store names it: <c>insert</c>, <c>get</c>, <c>query</c>, <c>count</c>, <c>remove</c>…</param>
/// <param name="Collection">The collection (type name) it worked on.</param>
/// <param name="Store">The store's name for keyed stores; null for the default store.</param>
/// <param name="System">The database provider, e.g. <c>sqlite</c>.</param>
/// <param name="DurationMs">How long the operation took.</param>
/// <param name="Rows">Documents returned or affected, when the store reports it.</param>
/// <param name="Outcome"><c>success</c>, <c>error</c> or <c>cancelled</c>.</param>
/// <param name="Error">The exception type and message, when it failed.</param>
/// <param name="FromDevFlow">True when one of this plugin's tools made the call, not the app.</param>
/// <param name="Documents">The documents written or removed, when payload capture is on.</param>
public sealed record OperationEvent(
    string Operation,
    string? Collection,
    string? Store,
    string? System,
    double? DurationMs,
    long? Rows,
    string Outcome,
    string? Error,
    bool FromDevFlow,
    IReadOnlyList<WrittenDocument>? Documents);

/// <summary>A document written or removed, captured by the payload interceptor.</summary>
/// <param name="Operation"><c>insert</c>, <c>update</c>, <c>upsert</c> or <c>delete</c>.</param>
/// <param name="Id">The document id.</param>
/// <param name="Json">The JSON stored, cut to the size limit. Null for deletes.</param>
public sealed record WrittenDocument(string Operation, string? Id, string? Json);
