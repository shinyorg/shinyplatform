namespace Shiny.DocumentDb.MauiDevFlow;

/// <summary>
/// Records each document after it is written, with the JSON the store saved. Registered only when
/// <see cref="DocumentDbDevFlowOptions.CapturePayloads"/> is on. It runs last, so it sees the document as the
/// app's own interceptors left it, and it never changes or cancels a write.
/// </summary>
sealed class DevFlowDocumentInterceptor(DocumentDbDevFlowRecorder recorder) : IDocumentInterceptor
{
    public int Order => int.MaxValue;

    public Task BeforeWrite(DocumentWriteContext ctx, CancellationToken ct) => Task.CompletedTask;

    public Task AfterWrite(DocumentWriteContext ctx, CancellationToken ct)
    {
        recorder.Written(ctx);
        return Task.CompletedTask;
    }
}
