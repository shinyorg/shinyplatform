using System.Diagnostics;

namespace Shiny.Net.HttpServer.MauiDevFlow;

// Added through the app's ShinyHttpServerBuilder. Middleware runs in registration order, so this is
// the outermost stage only when AddShinyHttpServerDevFlow is called before the app's own Configure.
// Recording never throws into the request: the recorder catches its own failures.

sealed class DevFlowHttpMiddleware(HttpServerDevFlowRecorder recorder) : IHttpMiddleware
{
    public async ValueTask InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var request = recorder.Begin(context);
        if (request is null)
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var started = Stopwatch.GetTimestamp();
        try
        {
            await next(context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            recorder.Complete(request, context, Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
        recorder.Complete(request, context, Stopwatch.GetElapsedTime(started), null);
    }
}
