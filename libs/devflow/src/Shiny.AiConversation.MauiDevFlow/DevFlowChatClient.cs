using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace Shiny.AiConversation.MauiDevFlow;

/// <summary>
/// Wraps the app's <see cref="IChatClientProvider"/>, so every chat client a session, the compactor or the
/// title generator gets is wrapped in <see cref="DevFlowChatClient"/>, whichever provider the app uses.
/// </summary>
sealed class DevFlowChatClientProvider(IChatClientProvider inner, AiConversationDevFlowRecorder recorder) : IChatClientProvider
{
    /// <summary>The app's provider.</summary>
    public IChatClientProvider Inner => inner;

    public int? ContextWindow => inner.ContextWindow;

    public bool SupportsImagesInToolResults => inner.SupportsImagesInToolResults;

    public async Task<IChatClient> GetChatClient(CancellationToken cancelToken = default)
    {
        IChatClient client;
        try
        {
            client = await inner.GetChatClient(cancelToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // e.g. no IChatClient registered: the turn fails with this, and the feed says why.
            recorder.Request(TimeSpan.Zero, null, null, "getting a chat client", ex);
            throw;
        }
        return new DevFlowChatClient(client, recorder);
    }
}

/// <summary>
/// Times each request to the model and records its model id and token usage. Sessions add function
/// invocation outside this client, so each round of a tool loop is its own request.
/// </summary>
sealed class DevFlowChatClient(IChatClient inner, AiConversationDevFlowRecorder recorder) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var response = await base.GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
            var calls = response.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>().Select(c => c.Name);
            recorder.Request(Stopwatch.GetElapsedTime(started), response.ModelId, response.Usage, Detail(response.FinishReason, calls), null);
            return response;
        }
        catch (Exception ex)
        {
            recorder.Request(Stopwatch.GetElapsedTime(started), options?.ModelId, null, null, ex);
            throw;
        }
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var started = Stopwatch.GetTimestamp();
        string? model = null;
        ChatFinishReason? finish = null;
        UsageDetails? usage = null;
        var calls = new List<string>();
        Exception? error = null;
        var completed = false;
        try
        {
            await using var enumerator = base.GetStreamingResponseAsync(messages, options, cancellationToken).GetAsyncEnumerator(cancellationToken);
            while (true)
            {
                ChatResponseUpdate update;
                try
                {
                    if (!await enumerator.MoveNextAsync().ConfigureAwait(false))
                        break;
                    update = enumerator.Current;
                }
                catch (Exception ex)
                {
                    error = ex;
                    throw;
                }

                model ??= update.ModelId;
                finish = update.FinishReason ?? finish;
                foreach (var content in update.Contents)
                {
                    if (content is UsageContent u)
                        (usage ??= new UsageDetails()).Add(u.Details);
                    else if (content is FunctionCallContent call)
                        calls.Add(call.Name);
                }
                yield return update;
            }
            completed = true;
        }
        finally
        {
            recorder.Request(Stopwatch.GetElapsedTime(started), model ?? options?.ModelId, usage, Detail(finish, calls), error, completed);
        }
    }

    // The wrapper doesn't own the app's client; disposing it must not dispose theirs.
    protected override void Dispose(bool disposing)
    {
    }

    static string? Detail(ChatFinishReason? finish, IEnumerable<string> calls)
    {
        var tools = string.Join(", ", calls);
        return (finish?.Value, tools.Length) switch
        {
            (null, 0) => null,
            (var reason, 0) => reason,
            (null, _) => "tools: " + tools,
            var (reason, _) => $"{reason}; tools: {tools}"
        };
    }
}
