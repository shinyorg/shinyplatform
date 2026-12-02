using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Shiny.AiConversation.Voice;
using Shiny.Speech;
using TextToSpeechOptions = Shiny.Speech.TextToSpeechOptions;

namespace Shiny.MauiDevFlow.Tests;

/// <summary>
/// A model that streams scripted replies. Each queued reply answers one request; the session's function
/// invocation sends another request after tool calls, so a tool loop needs one reply per round.
/// </summary>
public class ScriptedChatClient : IChatClient
{
    public const string Model = "scripted-model";

    readonly ConcurrentQueue<Func<CancellationToken, IAsyncEnumerable<ChatResponseUpdate>>> script = new();
    int requests;

    public int Requests => Volatile.Read(ref requests);

    public ScriptedChatClient Reply(params AIContent[] contents)
    {
        script.Enqueue(ct => Stream(contents, null, ct));
        return this;
    }

    /// <summary>Streams <paramref name="before"/>, then waits for <paramref name="gate"/> or cancellation.</summary>
    public ScriptedChatClient ReplyGated(TaskCompletionSource gate, params AIContent[] before)
    {
        script.Enqueue(ct => Stream(before, gate, ct));
        return this;
    }

    public ScriptedChatClient Throw(Exception ex)
    {
        script.Enqueue(_ => Throwing(ex));
        return this;
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref requests);
        if (!script.TryDequeue(out var next))
            throw new InvalidOperationException("No scripted response left");
        return next(cancellationToken);
    }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken);

    public object? GetService(Type serviceType, object? serviceKey = null)
        => serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose()
    {
    }

    public static TextContent Text(string text) => new(text);

    public static UsageContent Usage(long input, long output)
        => new(new UsageDetails { InputTokenCount = input, OutputTokenCount = output, TotalTokenCount = input + output });

    public static FunctionCallContent Call(string callId, string name, Dictionary<string, object?> args) => new(callId, name, args);

    static async IAsyncEnumerable<ChatResponseUpdate> Stream(AIContent[] contents, TaskCompletionSource? gate, [EnumeratorCancellation] CancellationToken ct)
    {
        await Task.Yield();
        foreach (var content in contents)
            yield return new ChatResponseUpdate(ChatRole.Assistant, [content]) { MessageId = "m", ModelId = Model };

        if (gate is not null)
            await gate.Task.WaitAsync(ct);
    }

    static async IAsyncEnumerable<ChatResponseUpdate> Throwing(Exception ex)
    {
        await Task.Yield();
        throw ex;
#pragma warning disable CS0162 // an iterator needs a yield
        yield break;
#pragma warning restore CS0162
    }
}

/// <summary>Stands in for the platform recognizer, so a voice conversation can be driven without a microphone.</summary>
public class FakeSpeechToText : ISpeechToTextService
{
    public bool IsSupported => true;
    public bool IsListening { get; private set; }
    public bool IsInputAnalysisSupported => true;

    public event EventHandler<SpeechRecognitionResult>? ResultReceived;
#pragma warning disable CS0067 // the interface requires them; the fake never raises them
    public event EventHandler<string>? KeywordHeard;
    public event EventHandler<SpeechRecognitionError>? Error;
#pragma warning restore CS0067
    public event EventHandler<double>? InputLevelChanged;

    public Task<AccessState> RequestAccess() => Task.FromResult(AccessState.Available);

    public Task Start(SpeechRecognitionOptions? options = null)
    {
        IsListening = true;
        return Task.CompletedTask;
    }

    public Task Stop()
    {
        IsListening = false;
        return Task.CompletedTask;
    }

    public void Final(string text) => ResultReceived?.Invoke(this, new SpeechRecognitionResult(text, true, 0.95f));
    public void Level(double level) => InputLevelChanged?.Invoke(this, level);
}

/// <summary>Stands in for the platform synthesizer.</summary>
public class FakeTextToSpeech : ITextToSpeechService
{
    readonly List<string> spoken = [];

    public IReadOnlyList<string> Spoken
    {
        get { lock (spoken) return spoken.ToList(); }
    }

    public bool IsSupported => true;
    public bool IsSpeaking => false;
    public bool CanSynthesizeToStream => false;
    public bool IsPlayerAnalysisSupported => false;
#pragma warning disable CS0067
    public event EventHandler<double>? AudioLevelChanged;
#pragma warning restore CS0067

    public Task<IReadOnlyList<VoiceInfo>> GetVoicesAsync(CultureInfo? culture = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<VoiceInfo>>([]);

    public async Task SpeakAsync(string text, TextToSpeechOptions? options = null, CancellationToken cancellationToken = default)
    {
        lock (spoken)
            spoken.Add(text);
        await Task.Yield();
    }

    public Task StopAsync() => Task.CompletedTask;

    public Task<Stream> SynthesizeToStreamAsync(string text, TextToSpeechOptions? options = null, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
}

/// <summary>Silent state-change sounds; the default provider needs an audio player.</summary>
public class SilentSounds : ISoundProvider
{
    public Task Play(AiAction action) => Task.CompletedTask;
}
