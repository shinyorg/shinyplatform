using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.AI;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.AiConversation.Voice;
using Shiny.MauiDevFlow;

namespace Shiny.AiConversation.MauiDevFlow;

/// <summary>
/// Records sessions, turns, model requests and voice activity. A singleton from app startup, so
/// conversations before the DevFlow agent starts are kept.
/// </summary>
public sealed class AiConversationDevFlowRecorder
{
    readonly Lock gate = new();
    readonly Dictionary<string, TrackedSession> sessions = [];
    // Turns that could not be read as they ran (superseded first); recorded when they end, from OnAfterTurn.
    readonly ConcurrentDictionary<string, long> unobservedTurns = new();
    int requests;
    int failedRequests;
    long inputTokens;
    long outputTokens;
    long totalTokens;
    long lastLevel;

    internal AiConversationDevFlowRecorder(AiConversationDevFlowOptions options)
    {
        Options = options;
        Turns = new DevFlowEventStream<TurnActivity>(options.Capacity);
        Voice = new DevFlowEventStream<VoiceActivity>(options.Capacity);
    }

    internal AiConversationDevFlowOptions Options { get; }

    /// <summary>Turns, tool calls and model requests, oldest first.</summary>
    public DevFlowEventStream<TurnActivity> Turns { get; }

    /// <summary>Voice conversation activity, oldest first.</summary>
    public DevFlowEventStream<VoiceActivity> Voice { get; }

    internal int Requests => Volatile.Read(ref requests);
    internal int FailedRequests => Volatile.Read(ref failedRequests);
    internal long TotalTokens => Interlocked.Read(ref totalTokens);
    internal long InputTokens => Interlocked.Read(ref inputTokens);
    internal long OutputTokens => Interlocked.Read(ref outputTokens);

    // ── sessions ─────────────────────────────────────────────────────────

    /// <summary>
    /// Remembers a session the app loaded or used. Sessions are held weakly, so the plugin never keeps one
    /// alive. <see cref="IAiSessionManager.Get"/> creates a new instance each time; the one used most recently
    /// stands for its id.
    /// </summary>
    internal void Track(IAiSession session)
    {
        lock (gate)
            sessions[session.SessionId] = new TrackedSession(new WeakReference<IAiSession>(session), DateTimeOffset.UtcNow);
    }

    internal void Forget(string sessionId)
    {
        lock (gate)
            sessions.Remove(sessionId);
    }

    /// <summary>Sessions still alive, most recently used first.</summary>
    internal IReadOnlyList<(IAiSession Session, DateTimeOffset LastActivity)> LiveSessions()
    {
        lock (gate)
        {
            var live = new List<(IAiSession, DateTimeOffset)>();
            foreach (var (id, tracked) in sessions.ToList())
            {
                if (tracked.Session.TryGetTarget(out var session))
                    live.Add((session, tracked.LastActivity));
                else
                    sessions.Remove(id);
            }
            return live.OrderByDescending(s => s.Item2).ToList();
        }
    }

    /// <summary>The session with <paramref name="sessionId"/>, or the most recently used one when it is null.</summary>
    internal IAiSession? Find(string? sessionId)
        => LiveSessions().Select(s => s.Session).FirstOrDefault(s => sessionId is null || s.SessionId == sessionId);

    internal void SessionLoaded(IAiSession session, bool isNew)
    {
        Track(session);
        Turns.Publish(new TurnActivity(isNew ? "session_started" : "session_loaded", session.SessionId, null, null, null, Content(session.Title)));
    }

    internal void Compacted(CompactionContext context)
        => Turns.Publish(new TurnActivity(
            "compacted",
            context.Session.SessionId,
            null,
            null,
            null,
            Content(context.Summary?.Text),
            Outcome: context.WasHardTrim ? "hard_trim" : "summarized"));

    // ── turns ────────────────────────────────────────────────────────────

    /// <summary>
    /// Called before a turn is sent. Reads the turn's own events, which start with <c>TurnStarted</c> and end
    /// when the turn does, so the reader never outlives the turn.
    /// </summary>
    internal void TurnStarting(IAiSession session, string turnId)
    {
        Track(session);
        if (session.ActiveTurn is { } turn && turn.TurnId == turnId)
            _ = Task.Run(() => Observe(session.SessionId, turn));
        else
        {
            // Superseded before it got here; recorded when it ends.
            unobservedTurns[turnId] = Stopwatch.GetTimestamp();
        }
    }

    internal void TurnEnded(string sessionId, string turnId, AiTurnResult result)
    {
        if (!unobservedTurns.TryRemove(turnId, out var started))
            return;
        PublishEnd(sessionId, turnId, result, Stopwatch.GetElapsedTime(started), null);
    }

    async Task Observe(string sessionId, IAiTurn turn)
    {
        DateTimeOffset? started = null;
        var clock = Stopwatch.GetTimestamp();
        try
        {
            await foreach (var e in turn.Events.ConfigureAwait(false))
            {
                switch (e)
                {
                    case TurnStarted s:
                        started = s.Timestamp;
                        Turns.Publish(new TurnActivity("turn_started", sessionId, turn.TurnId, null, null, Content(s.UserMessage?.Text), Outcome: s.UserMessage?.Source.ToString()));
                        break;

                    case ToolCallStarted t:
                        Turns.Publish(new TurnActivity("tool_call", sessionId, turn.TurnId, t.Name, t.CallId, Content(t.ArgumentsJson)));
                        break;

                    case ToolCallCompleted c:
                        Turns.Publish(new TurnActivity("tool_result", sessionId, turn.TurnId, c.Name, c.CallId, Content(c.Result), c.IsError));
                        break;

                    case QuestionsAsked q:
                        Turns.Publish(new TurnActivity("questions", sessionId, turn.TurnId, null, null, Content(string.Join(" | ", q.Questions.Select(x => x.Text)))));
                        break;

                    case TurnCompleted c:
                        PublishEnd(sessionId, turn.TurnId, c.Result, Elapsed(started, c.Timestamp, clock), null);
                        break;

                    case TurnInterrupted i:
                        PublishEnd(sessionId, turn.TurnId, i.Result, Elapsed(started, i.Timestamp, clock), null);
                        break;

                    case TurnFailed f:
                        PublishEnd(sessionId, turn.TurnId, f.Result, Elapsed(started, f.Timestamp, clock), f.Error);
                        break;
                }
            }
        }
        catch (Exception ex)
        {
            Turns.Publish(new TurnActivity("plugin_error", sessionId, turn.TurnId, null, null, null, Error: Describe.Error(ex)));
        }
    }

    void PublishEnd(string sessionId, string turnId, AiTurnResult result, TimeSpan elapsed, Exception? error)
    {
        var kind = result.Outcome switch
        {
            AiTurnOutcome.Completed or AiTurnOutcome.AwaitingUser => "turn_completed",
            AiTurnOutcome.Interrupted or AiTurnOutcome.Superseded => "turn_interrupted",
            _ => "turn_failed"
        };
        var usage = result.Usage;
        Turns.Publish(new TurnActivity(
            kind,
            sessionId,
            turnId,
            null,
            null,
            Content(result.Reply?.Text),
            Outcome: result.Outcome.ToString(),
            DurationMs: Describe.Milliseconds(elapsed),
            InputTokens: usage?.InputTokens,
            OutputTokens: usage?.OutputTokens,
            TotalTokens: usage?.TotalTokens,
            Error: Describe.Error(error ?? result.Error)));
    }

    static TimeSpan Elapsed(DateTimeOffset? started, DateTimeOffset ended, long clock)
        => started is { } s ? ended - s : Stopwatch.GetElapsedTime(clock);

    // ── model requests ───────────────────────────────────────────────────

    internal void Request(TimeSpan elapsed, string? model, UsageDetails? usage, string? detail, Exception? exception, bool completed = true)
    {
        Interlocked.Increment(ref requests);
        if (exception is not null && exception is not OperationCanceledException)
            Interlocked.Increment(ref failedRequests);
        if (usage is not null)
        {
            Interlocked.Add(ref inputTokens, usage.InputTokenCount ?? 0);
            Interlocked.Add(ref outputTokens, usage.OutputTokenCount ?? 0);
            Interlocked.Add(ref totalTokens, usage.TotalTokenCount ?? (usage.InputTokenCount ?? 0) + (usage.OutputTokenCount ?? 0));
        }

        Turns.Publish(new TurnActivity(
            "request",
            null,
            null,
            null,
            null,
            detail,
            Outcome: exception switch
            {
                null when completed => "ok",
                null or OperationCanceledException => "cancelled",
                _ => "error"
            },
            DurationMs: Describe.Milliseconds(elapsed),
            InputTokens: usage?.InputTokenCount,
            OutputTokens: usage?.OutputTokenCount,
            TotalTokens: usage?.TotalTokenCount,
            Model: model,
            Error: exception is OperationCanceledException ? null : Describe.Error(exception)));
    }

    // ── voice ────────────────────────────────────────────────────────────

    internal void Record(VoiceEvent e)
    {
        switch (e)
        {
            case VoiceStateChanged s:
                Voice.Publish(new VoiceActivity("state", s.State.ToString()));
                break;
            case InterimTranscript t:
                Voice.Publish(new VoiceActivity("interim", Text: Content(t.Text)));
                break;
            case FinalTranscript t:
                Voice.Publish(new VoiceActivity("final", Text: Content(t.Text)));
                break;
            case SpeakingSentence s:
                Voice.Publish(new VoiceActivity("speaking", Text: Content(s.Text)));
                break;
            case SpeechInterrupted i:
                Voice.Publish(new VoiceActivity("interrupted", Text: Content(i.HeardText), Reason: i.Reason.ToString(), SpokenText: Content(i.SpokenText)));
                break;
            case ResponseLatency l:
                Voice.Publish(new VoiceActivity("latency", DurationMs: Describe.Milliseconds(l.Latency)));
                break;
            case VoiceError err:
                Voice.Publish(new VoiceActivity("error", Error: Describe.Error(err.Error)));
                break;
            case Shiny.AiConversation.Voice.AudioLevel level when ShouldRecordLevel():
                Voice.Publish(new VoiceActivity("level", Input: Math.Round(level.Input, 3), Output: Math.Round(level.Output, 3)));
                break;
        }
    }

    bool ShouldRecordLevel()
    {
        if (!Options.CaptureAudioLevels)
            return false;

        var now = Stopwatch.GetTimestamp();
        var previous = Interlocked.Read(ref lastLevel);
        if (previous != 0 && Stopwatch.GetElapsedTime(previous, now) < Options.AudioLevelInterval)
            return false;
        return Interlocked.CompareExchange(ref lastLevel, now, previous) == previous;
    }

    // ── shared ───────────────────────────────────────────────────────────

    /// <summary>Conversation text, cut to length, or null when content capture is off.</summary>
    internal string? Content(string? text)
    {
        if (!Options.CaptureContent || text is null)
            return null;
        return text.Length <= Options.MaxTextLength ? text : text[..Options.MaxTextLength] + "…";
    }

    internal void Clear()
    {
        Turns.Clear();
        Voice.Clear();
        Interlocked.Exchange(ref requests, 0);
        Interlocked.Exchange(ref failedRequests, 0);
        Interlocked.Exchange(ref inputTokens, 0);
        Interlocked.Exchange(ref outputTokens, 0);
        Interlocked.Exchange(ref totalTokens, 0);
    }

    sealed record TrackedSession(WeakReference<IAiSession> Session, DateTimeOffset LastActivity);
}

/// <summary>One step of a conversation turn, or one request to the model.</summary>
/// <param name="Kind">
/// <c>session_started</c>, <c>session_loaded</c>, <c>turn_started</c>, <c>tool_call</c>, <c>tool_result</c>,
/// <c>questions</c>, <c>turn_completed</c>, <c>turn_interrupted</c>, <c>turn_failed</c>, <c>compacted</c>,
/// <c>request</c>, or <c>plugin_error</c> when the plugin itself could not read a turn.
/// </param>
/// <param name="SessionId">The session; null for model requests, which the chat client can't attribute.</param>
/// <param name="TurnId">The turn.</param>
/// <param name="Tool">For tool calls and results, the tool name.</param>
/// <param name="CallId">For tool calls and results, the call id that pairs them.</param>
/// <param name="Text">
/// The user message, tool arguments, tool result or reply, cut to length. For requests, the finish reason
/// and any tools the model asked for.
/// </param>
/// <param name="IsError">For tool results, whether the tool failed.</param>
/// <param name="Outcome">
/// For turn ends, the outcome (<c>Completed</c>, <c>AwaitingUser</c>, <c>Interrupted</c>, <c>Superseded</c>,
/// <c>Failed</c>); for turn starts, the message source; for requests, <c>ok</c>, <c>error</c> or <c>cancelled</c>.
/// </param>
/// <param name="DurationMs">For turn ends and requests, how long they took.</param>
/// <param name="InputTokens">Input tokens, when the model reported them.</param>
/// <param name="OutputTokens">Output tokens, when the model reported them.</param>
/// <param name="TotalTokens">Total tokens, when the model reported them.</param>
/// <param name="Model">For requests, the model id the provider reported.</param>
/// <param name="Error">The error, when something failed.</param>
public sealed record TurnActivity(
    string Kind,
    string? SessionId,
    string? TurnId,
    string? Tool,
    string? CallId,
    string? Text,
    bool? IsError = null,
    string? Outcome = null,
    double? DurationMs = null,
    long? InputTokens = null,
    long? OutputTokens = null,
    long? TotalTokens = null,
    string? Model = null,
    string? Error = null);

/// <summary>One thing that happened in the voice conversation.</summary>
/// <param name="Kind">
/// <c>state</c>, <c>interim</c>, <c>final</c>, <c>speaking</c>, <c>interrupted</c>, <c>latency</c>,
/// <c>error</c> or <c>level</c>.
/// </param>
/// <param name="State">For state changes, the new state.</param>
/// <param name="Text">The transcript, the sentence being spoken, or what interrupted the reply.</param>
/// <param name="Reason">For interruptions, why.</param>
/// <param name="SpokenText">For interruptions, what had been spoken of the reply.</param>
/// <param name="DurationMs">For latency, the time from the end of the user's speech to the first audio.</param>
/// <param name="Input">For levels, the microphone level from 0 to 1.</param>
/// <param name="Output">For levels, the speaker level from 0 to 1.</param>
/// <param name="Error">The error.</param>
public sealed record VoiceActivity(
    string Kind,
    string? State = null,
    string? Text = null,
    string? Reason = null,
    string? SpokenText = null,
    double? DurationMs = null,
    double? Input = null,
    double? Output = null,
    string? Error = null);
