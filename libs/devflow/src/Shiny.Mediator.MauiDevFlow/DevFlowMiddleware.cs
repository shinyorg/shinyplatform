using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Shiny.Mediator.MauiDevFlow;

// Outermost middleware for each kind of message (the lowest order runs first), so the recorded
// duration includes every other middleware and the outcome is what the caller saw.

[MiddlewareOrder(int.MinValue)]
sealed class DevFlowRequestMiddleware<TRequest, TResult>(MediatorDevFlowRecorder recorder)
    : IRequestMiddleware<TRequest, TResult>
    where TRequest : IRequest<TResult>
{
    public async Task<TResult> Process(IMediatorContext context, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var result = await next().ConfigureAwait(false);
            recorder.Record("request", context, Stopwatch.GetElapsedTime(started), null);
            return result;
        }
        catch (Exception ex)
        {
            recorder.Record("request", context, Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
    }
}

[MiddlewareOrder(int.MinValue)]
sealed class DevFlowCommandMiddleware<TCommand>(MediatorDevFlowRecorder recorder)
    : ICommandMiddleware<TCommand>
    where TCommand : ICommand
{
    public async Task Process(IMediatorContext context, CommandHandlerDelegate next, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await next().ConfigureAwait(false);
            recorder.Record("command", context, Stopwatch.GetElapsedTime(started), null);
        }
        catch (Exception ex)
        {
            recorder.Record("command", context, Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
    }
}

// Event middleware runs once per handler, so each handler of an event is its own entry.
[MiddlewareOrder(int.MinValue)]
sealed class DevFlowEventMiddleware<TEvent>(MediatorDevFlowRecorder recorder)
    : IEventMiddleware<TEvent>
    where TEvent : IEvent
{
    public async Task Process(IMediatorContext context, EventHandlerDelegate next, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await next().ConfigureAwait(false);
            recorder.Record("event", context, Stopwatch.GetElapsedTime(started), null);
        }
        catch (Exception ex)
        {
            recorder.Record("event", context, Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
    }
}

// A stream is recorded once, when it ends: completed, failed, or abandoned by the caller.
[MiddlewareOrder(int.MinValue)]
sealed class DevFlowStreamMiddleware<TRequest, TResult>(MediatorDevFlowRecorder recorder)
    : IStreamRequestMiddleware<TRequest, TResult>
    where TRequest : IStreamRequest<TResult>
{
    public async IAsyncEnumerable<TResult> Process(
        IMediatorContext context,
        StreamRequestHandlerDelegate<TResult> next,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var items = 0;
        Exception? error = null;
        try
        {
            await using var enumerator = next().GetAsyncEnumerator(cancellationToken);
            while (true)
            {
                TResult item;
                try
                {
                    if (!await enumerator.MoveNextAsync().ConfigureAwait(false))
                        break;
                    item = enumerator.Current;
                }
                catch (Exception ex)
                {
                    error = ex;
                    throw;
                }

                items++;
                yield return item;
            }
        }
        finally
        {
            recorder.Record("stream", context, Stopwatch.GetElapsedTime(started), error, items);
        }
    }
}
