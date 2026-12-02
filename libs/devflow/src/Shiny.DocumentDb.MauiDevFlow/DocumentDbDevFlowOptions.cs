namespace Shiny.DocumentDb.MauiDevFlow;

/// <summary>Options for the Shiny.DocumentDb DevFlow plugin.</summary>
public sealed class DocumentDbDevFlowOptions
{
    /// <summary>How many operation events the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>
    /// Include the JSON of each document written (insert, update, upsert) and the id of each one removed in
    /// the operation's event. Off by default, because it works by registering an
    /// <see cref="IDocumentInterceptor"/>, and any per-document interceptor changes how the store writes: batch
    /// inserts go one document at a time and every single write runs in an implicit unit of work. Turn it on
    /// to see what the app stores, not to measure write performance.
    /// </summary>
    public bool CapturePayloads { get; set; }

    /// <summary>Document JSON in an event longer than this many characters is cut. Tool results are not cut.</summary>
    public int MaxPayloadLength { get; set; } = 4096;

    /// <summary>How many documents the <c>query</c> tool returns when the caller does not say.</summary>
    public int DefaultQueryLimit { get; set; } = 50;

    /// <summary>The most documents the <c>query</c> tool returns, whatever the caller asks for.</summary>
    public int MaxQueryLimit { get; set; } = 500;
}
