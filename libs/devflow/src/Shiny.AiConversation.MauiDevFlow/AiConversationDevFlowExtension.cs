using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.AiConversation.Voice;
using Shiny.MauiDevFlow;

namespace Shiny.AiConversation.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.AiConversation. Registered by
/// <see cref="AiConversationDevFlowServiceCollectionExtensions.AddShinyAiConversationDevFlow"/>.
/// </summary>
public sealed class AiConversationDevFlowExtension(AiConversationDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.AiConversation: live sessions with state, token usage, context pressure and pending questions; a feed of turns, tool calls and model requests with durations and tokens; voice conversation events; and tools to send a message, interrupt a reply and push to talk.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.ai";

    const string Category = "ai";

    CancellationTokenSource? voiceCts;
    Task voiceLoop = Task.CompletedTask;

    /// <summary>Tools are published to MCP as <c>ext_ai_*</c>.</summary>
    public override string? ToolPrefix => "ai";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Whether Shiny.AiConversation and its voice package are registered, which chat client provider the app uses, how many sessions are live, model requests and tokens so far, and the voice conversation's state, attached session and options.",
            "GET",
            "/status",
            Tool.Sync(_ => GetStatus()),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "sessions",
            "Live conversation sessions, most recently used first: id, title, state (idle, thinking, responding, awaiting the user, compacting), token usage, context window use and pressure, the questions the assistant is waiting on, the running turn, and whether voice is attached.",
            "GET",
            "/sessions",
            Tool.Sync(_ => recorder.LiveSessions().Select(s => Summarize(s.Session, s.LastActivity))),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "messages",
            "The most recent messages of a session, oldest first: role, source, status, text, tool calls and results, and token usage. Uses the most recently used session unless sessionId is given.",
            "GET",
            "/messages",
            async request =>
            {
                if (FindSession(request) is not { } session)
                    return NoSession(request);

                var limit = Math.Clamp(request.GetInt("limit", 20), 1, 200);
                var page = await session.GetMessages(null, limit, request.CancellationToken).ConfigureAwait(false);
                return DevFlowResponse.Json(new MessagesPage(session.SessionId, page.HasMore, page.Messages.Select(Summarize).ToList()));
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "sessionId": { "type": "string", "description": "Omit for the most recently used session." },
                    "limit": { "type": "integer", "description": "How many messages, 1 to 200. Defaults to 20." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "send",
            "Sends a typed message to a session, as if the user had typed it in the app, and waits for the reply unless wait=false. Uses the most recently used session unless sessionId is given. Refuses while a turn is running, since sending would cancel it, unless supersede=true.",
            "POST",
            "/send",
            Send,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "required": ["text"],
                  "properties": {
                    "text": { "type": "string" },
                    "sessionId": { "type": "string", "description": "Omit for the most recently used session." },
                    "wait": { "type": "boolean", "description": "Wait for the turn to end. Defaults to true." },
                    "timeoutSeconds": { "type": "integer", "description": "How long to wait. Defaults to 120." },
                    "supersede": { "type": "boolean", "description": "Send even if a turn is running, which cancels it." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "interrupt",
            "Interrupts the turn running in a session, as when the user cuts the assistant off. Pass spokenText with what had been read aloud, so the stored reply ends there.",
            "POST",
            "/interrupt",
            request =>
            {
                if (FindSession(request) is not { } session)
                    return Task.FromResult(NoSession(request));
                if (session.ActiveTurn is not { } turn)
                    return Task.FromResult(DevFlowResponse.Error($"No turn is running in session {session.SessionId}.", 409));

                turn.Interrupt(request.GetString("spokenText"));
                return Task.FromResult(DevFlowResponse.Json(new TurnRef(session.SessionId, turn.TurnId)));
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "sessionId": { "type": "string", "description": "Omit for the most recently used session." },
                    "spokenText": { "type": "string", "description": "What had been spoken of the reply." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "push_to_talk",
            "Presses the voice conversation's push-to-talk button: it starts listening, or stops the assistant speaking and listens. On a simulator, pair it with the Shiny.Speech plugin's simulate_speech tool to say something.",
            "POST",
            "/push-to-talk",
            async _ =>
            {
                var (voice, error) = AttachedVoice();
                if (voice is null)
                    return error!;

                await voice.PushToTalk().ConfigureAwait(false);
                return DevFlowResponse.Json(new VoiceRef(voice.State.ToString(), voice.Session?.SessionId));
            },
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "stop_speaking",
            "Stops the voice conversation reading the reply aloud.",
            "POST",
            "/stop-speaking",
            async _ =>
            {
                var (voice, error) = AttachedVoice();
                if (voice is null)
                    return error!;

                await voice.StopSpeaking().ConfigureAwait(false);
                return DevFlowResponse.Json(new VoiceRef(voice.State.ToString(), voice.Session?.SessionId));
            },
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's turn and voice feeds and its request totals. Conversations are not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "turns",
            "Each turn as it runs: started with the user's message, every tool call with its arguments and result, questions asked, and how it ended with duration and token usage. Also every request to the model, with model id, duration, tokens and finish reason.",
            recorder.Turns,
            ["kind", "sessionId", "tool", "text", "outcome", "durationMs", "totalTokens", "error"]);

        builder.MapStream(
            "voice",
            "The voice conversation as it happens: state changes, interim and final transcripts, each sentence spoken, interruptions, response latency, errors, and (when enabled) throttled audio levels.",
            recorder.Voice,
            ["kind", "state", "text", "reason", "durationMs", "error"]);
    }

    /// <summary>Follows the voice conversation's events, when Shiny.AiConversation.Voice is registered.</summary>
    protected override Task StartAsync(IDevFlowExtensionContext context, CancellationToken cancellationToken)
    {
        if (Voice() is not { } voice)
            return Task.CompletedTask;

        voiceCts = new CancellationTokenSource();
        var token = voiceCts.Token;
        voiceLoop = Task.Run(() => WatchVoice(voice, context.Logger, token), CancellationToken.None);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (voiceCts is null)
            return;

        voiceCts.Cancel();
        await voiceLoop.ConfigureAwait(false);
        voiceCts.Dispose();
        voiceCts = null;
    }

    async Task WatchVoice(IVoiceConversation voice, ILogger logger, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await foreach (var e in voice.GetEvents(ct).ConfigureAwait(false))
                    recorder.Record(e);
                return;   // the voice conversation was disposed
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // e.g. the subscription fell behind and was dropped; subscribe again.
                logger.LogWarning(ex, "Reading voice conversation events failed; subscribing again");
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    internal AiStatus GetStatus()
    {
        var provider = TryGet<IChatClientProvider>();
        var inner = provider is DevFlowChatClientProvider wrapped ? wrapped.Inner : provider;
        var isService = services.GetService<IServiceProviderIsService>();
        return new AiStatus(
            TryGet<IAiSessionManager>() is not null,
            inner is null ? null : Describe.TypeName(inner.GetType()),
            isService?.IsService(typeof(IChatClient)),
            provider?.ContextWindow,
            recorder.LiveSessions().Count,
            recorder.Requests,
            recorder.FailedRequests,
            recorder.InputTokens,
            recorder.OutputTokens,
            recorder.TotalTokens,
            GetVoiceStatus(),
            recorder.Options.CaptureContent);
    }

    VoiceStatus GetVoiceStatus()
    {
        if (Voice() is not { } voice)
            return new VoiceStatus(false, null, null, null, "Shiny.AiConversation.Voice is not registered.");

        var session = voice.Session;
        return new VoiceStatus(
            true,
            voice.State.ToString(),
            session?.SessionId,
            voice.Options is { } o
                ? new VoiceOptionsSummary(
                    o.WakeWord,
                    o.Interruption.ToString(),
                    o.QuietWords,
                    o.AnswerInterruptions,
                    o.FollowUpTimeout is { } followUp ? Describe.Milliseconds(followUp) : null,
                    o.Acknowledgement.ToString(),
                    o.SpeechToText?.Culture?.Name)
                : null,
            session is null ? "Voice is not attached to a session." : null);
    }

    async Task<DevFlowResponse> Send(DevFlowRequest request)
    {
        if (request.GetString("text") is not { } text)
            return DevFlowResponse.Error("text is required");
        if (FindSession(request) is not { } session)
            return NoSession(request);
        if (session.ActiveTurn is { } running && !request.GetBool("supersede"))
            return DevFlowResponse.Error(
                $"Turn {running.TurnId} is still running in session {session.SessionId}. Wait for it, interrupt it, or pass supersede=true.",
                409);

        IAiTurn turn;
        try
        {
            turn = session.Send(AiInput.Text(text, MessageSource.Typed));
        }
        catch (ObjectDisposedException)
        {
            recorder.Forget(session.SessionId);
            return DevFlowResponse.Error($"Session {session.SessionId} was disposed by the app.", 410);
        }

        if (!request.GetBool("wait", true))
            return DevFlowResponse.Json(new SendResult(session.SessionId, turn.TurnId, "Running", null, null, null, null));

        var timeout = TimeSpan.FromSeconds(Math.Max(1, request.GetInt("timeoutSeconds", 120)));
        AiTurnResult result;
        try
        {
            result = await turn.Completion.WaitAsync(timeout, request.CancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return DevFlowResponse.Json(new SendResult(session.SessionId, turn.TurnId, "Running", null, null, null, null));
        }

        return DevFlowResponse.Json(new SendResult(
            session.SessionId,
            turn.TurnId,
            result.Outcome.ToString(),
            recorder.Content(result.Reply?.Text),
            result.Usage,
            result.Questions is { Count: > 0 } questions ? questions : null,
            Describe.Error(result.Error)));
    }

    IAiSession? FindSession(DevFlowRequest request) => recorder.Find(request.GetString("sessionId"));

    DevFlowResponse NoSession(DevFlowRequest request)
    {
        if (TryGet<IAiSessionManager>() is null)
            return DevFlowResponse.Error("Shiny.AiConversation is not registered in the app.", 409);
        return request.GetString("sessionId") is { } id
            ? DevFlowResponse.NotFound($"No live session {id}. The sessions tool lists them.")
            : DevFlowResponse.Error("The app has no live session. Start one in the app first.", 409);
    }

    (IVoiceConversation? Voice, DevFlowResponse? Error) AttachedVoice()
    {
        if (Voice() is not { } voice)
            return (null, DevFlowResponse.Error("Shiny.AiConversation.Voice is not registered in the app.", 409));
        if (voice.Session is null)
            return (null, DevFlowResponse.Error("The voice conversation is not attached to a session. The app attaches it with IVoiceConversation.Attach.", 409));
        return (voice, null);
    }

    IVoiceConversation? Voice() => TryGet<IVoiceConversation>();

    T? TryGet<T>() where T : class
    {
        try
        {
            return services.GetService<T>();
        }
        catch (Exception)
        {
            // A registration that can't be built (e.g. voice without speech services) counts as missing.
            return null;
        }
    }

    SessionSummary Summarize(IAiSession session, DateTimeOffset lastActivity)
    {
        var voiceSession = Voice()?.Session;
        return new SessionSummary(
            session.SessionId,
            session.Title,
            session.State.ToString(),
            session.Settings?.Profile,
            session.Started,
            lastActivity,
            session.Usage,
            session.Context,
            session.PendingQuestions,
            session.ActiveTurn?.TurnId,
            voiceSession is not null && voiceSession.SessionId == session.SessionId);
    }

    MessageSummary Summarize(AiMessageDocument message)
    {
        var calls = message.Parts.OfType<ToolCallPart>().Select(p => new ToolCallSummary(p.Name, p.CallId, recorder.Content(p.ArgumentsJson))).ToList();
        var results = message.Parts.OfType<ToolResultPart>().Select(p => new ToolResultSummary(p.Name, p.CallId, recorder.Content(p.Result), p.IsError)).ToList();
        return new MessageSummary(
            message.Sequence,
            message.Role.ToString(),
            message.Source.ToString(),
            message.Status.ToString(),
            message.Timestamp,
            recorder.Content(message.Text),
            recorder.Content(message.SpokenText),
            calls.Count > 0 ? calls : null,
            results.Count > 0 ? results : null,
            message.Parts.OfType<ImagePart>().Count(),
            message.Usage);
    }
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="SessionManagerRegistered">True when <c>AddShinyAiConversation</c> was called.</param>
/// <param name="ChatClientProvider">The app's chat client provider type.</param>
/// <param name="ChatClientRegistered">
/// Whether an <c>IChatClient</c> is registered. The default provider needs one; other providers may not.
/// </param>
/// <param name="ContextWindow">The model's context window in tokens, when the provider knows it.</param>
/// <param name="LiveSessions">Sessions the app has loaded and not yet released.</param>
/// <param name="Requests">Requests to the model since the app started or the plugin was cleared.</param>
/// <param name="FailedRequests">Of those, how many failed.</param>
/// <param name="InputTokens">Input tokens the model reported.</param>
/// <param name="OutputTokens">Output tokens the model reported.</param>
/// <param name="TotalTokens">Total tokens the model reported.</param>
/// <param name="Voice">The voice conversation.</param>
/// <param name="CapturingContent">Whether messages, tool arguments and results are included.</param>
public sealed record AiStatus(
    bool SessionManagerRegistered,
    string? ChatClientProvider,
    bool? ChatClientRegistered,
    int? ContextWindow,
    int LiveSessions,
    int Requests,
    int FailedRequests,
    long InputTokens,
    long OutputTokens,
    long TotalTokens,
    VoiceStatus Voice,
    bool CapturingContent);

/// <summary>Voice conversation state.</summary>
/// <param name="Registered">True when Shiny.AiConversation.Voice is registered.</param>
/// <param name="State">Off, WaitingForWakeWord, Listening, FollowUp, Thinking, Speaking or Paused.</param>
/// <param name="SessionId">The session voice is attached to.</param>
/// <param name="Options">The options it was attached with.</param>
/// <param name="Note">Why voice tools won't work, when they won't.</param>
public sealed record VoiceStatus(bool Registered, string? State, string? SessionId, VoiceOptionsSummary? Options, string? Note);

/// <summary>The voice options that shape a conversation.</summary>
public sealed record VoiceOptionsSummary(
    string? WakeWord,
    string Interruption,
    IReadOnlyList<string>? QuietWords,
    bool AnswerInterruptions,
    double? FollowUpTimeoutMs,
    string Acknowledgement,
    string? Culture);

/// <summary>A live session, from the <c>sessions</c> tool.</summary>
public sealed record SessionSummary(
    string SessionId,
    string? Title,
    string State,
    string? Profile,
    DateTimeOffset Started,
    DateTimeOffset LastActivity,
    SessionUsage Usage,
    ContextSnapshot Context,
    IReadOnlyList<AiQuestion> PendingQuestions,
    string? ActiveTurnId,
    bool VoiceAttached);

/// <summary>Result of the <c>messages</c> tool.</summary>
public sealed record MessagesPage(string SessionId, bool HasMore, IReadOnlyList<MessageSummary> Messages);

/// <summary>One stored message.</summary>
public sealed record MessageSummary(
    long Sequence,
    string Role,
    string Source,
    string Status,
    DateTimeOffset Timestamp,
    string? Text,
    string? SpokenText,
    IReadOnlyList<ToolCallSummary>? ToolCalls,
    IReadOnlyList<ToolResultSummary>? ToolResults,
    int Images,
    UsageSnapshot? Usage);

/// <summary>A tool the assistant called.</summary>
public sealed record ToolCallSummary(string Name, string CallId, string? Arguments);

/// <summary>What a tool returned.</summary>
public sealed record ToolResultSummary(string Name, string CallId, string? Result, bool IsError);

/// <summary>Result of the <c>send</c> tool.</summary>
/// <param name="SessionId">The session the message went to.</param>
/// <param name="TurnId">The turn it started.</param>
/// <param name="Outcome"><c>Running</c> when not waited for or still going; otherwise how the turn ended.</param>
/// <param name="Reply">The assistant's reply.</param>
/// <param name="Usage">Tokens the turn used.</param>
/// <param name="Questions">Questions the assistant asked, which the app is now waiting on.</param>
/// <param name="Error">Why the turn failed.</param>
public sealed record SendResult(
    string SessionId,
    string TurnId,
    string Outcome,
    string? Reply,
    UsageSnapshot? Usage,
    IReadOnlyList<AiQuestion>? Questions,
    string? Error);

/// <summary>Result of the <c>interrupt</c> tool.</summary>
public sealed record TurnRef(string SessionId, string TurnId);

/// <summary>Result of the voice tools.</summary>
public sealed record VoiceRef(string State, string? SessionId);
