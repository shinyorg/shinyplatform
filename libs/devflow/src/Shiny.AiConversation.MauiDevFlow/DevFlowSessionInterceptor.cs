namespace Shiny.AiConversation.MauiDevFlow;

// Interceptors are a list, so this one runs alongside the app's own whatever the registration order.
// It adds no tools or prompts; it only watches.

sealed class DevFlowSessionInterceptor(AiConversationDevFlowRecorder recorder) : ISessionInterceptor
{
    public Task OnSessionLoaded(SessionLoadedContext context)
    {
        recorder.SessionLoaded(context.Session, context.IsNew);
        return Task.CompletedTask;
    }

    public Task OnBeforeTurn(TurnContext context)
    {
        recorder.TurnStarting(context.Session, context.TurnId);
        return Task.CompletedTask;
    }

    public Task OnAfterTurn(TurnContext context, AiTurnResult result)
    {
        recorder.TurnEnded(context.Session.SessionId, context.TurnId, result);
        return Task.CompletedTask;
    }

    public Task OnCompacted(CompactionContext context)
    {
        recorder.Compacted(context);
        return Task.CompletedTask;
    }
}
