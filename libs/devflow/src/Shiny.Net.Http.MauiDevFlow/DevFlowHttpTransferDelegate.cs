namespace Shiny.Net.Http.MauiDevFlow;

/// <summary>
/// An extra transfer delegate. Every Shiny transfer manager calls all registered
/// <see cref="IHttpTransferDelegate"/>s (and Android's foreground service only asks those that implement
/// <c>IAndroidForegroundServiceDelegate</c> for its notification, which this one doesn't), so the app's
/// own delegates run as before. It only records; it never requeues.
/// </summary>
sealed class DevFlowHttpTransferDelegate(HttpTransfersDevFlowRecorder recorder) : IHttpTransferDelegate
{
    public Task OnError(HttpTransferRequest request, int statusCode, Exception ex)
    {
        recorder.Failed(request, statusCode, ex);
        return Task.CompletedTask;
    }

    public Task OnCompleted(HttpTransferRequest request)
    {
        recorder.Completed(request);
        return Task.CompletedTask;
    }
}
