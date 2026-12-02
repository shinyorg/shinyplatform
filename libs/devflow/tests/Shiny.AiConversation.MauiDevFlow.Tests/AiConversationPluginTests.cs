using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shiny.AiConversation;
using Shiny.AiConversation.MauiDevFlow;
using Shiny.AiConversation.Voice;
using Shiny.Speech;
using static Shiny.MauiDevFlow.Tests.ScriptedChatClient;

namespace Shiny.MauiDevFlow.Tests;

public class AiConversationPluginTests
{
    const string Ns = AiConversationDevFlowExtension.ExtensionNamespace;

    readonly ScriptedChatClient chat = new();
    readonly FakeSpeechToText stt = new();
    readonly FakeTextToSpeech tts = new();

    [Fact]
    public async Task ASessionStartedThroughTheManager_AppearsInSessions()
    {
        await using var host = Start();
        await using var session = await host.Services.GetRequiredService<IAiSessionManager>().Start(new AiSessionSettings { Profile = "support" });

        var sessions = await host.CallAsync(Ns, "sessions");

        var listed = Assert.Single(sessions.EnumerateArray());
        Assert.Equal(session.SessionId, listed.Str("sessionId"));
        Assert.Equal("Idle", listed.Str("state"));
        Assert.Equal("support", listed.Str("profile"));
        Assert.Equal(0, listed.GetProperty("usage").GetProperty("totalTokens").GetInt64());
        Assert.Equal(0, listed.GetProperty("pendingQuestions").GetArrayLength());
        Assert.False(listed.GetProperty("voiceAttached").GetBoolean());

        var started = await host.WaitForEventAsync(Ns, "turns", e => e.Str("kind") == "session_started");
        Assert.Equal(session.SessionId, started.Str("sessionId"));
    }

    [Fact]
    public async Task Send_RunsATurn_AndTheFeedShowsToolCallsResultsRequestsAndUsage()
    {
        chat.Reply(Call("c1", "get_weather", new() { ["city"] = "Paris" }), Usage(100, 10));
        chat.Reply(Text("Sunny in Paris."), Usage(150, 20));
        await using var host = Start();
        await using var session = await host.Services.GetRequiredService<IAiSessionManager>().Start();

        var sent = await host.CallAsync(Ns, "send", new { text = "Weather in Paris?" });

        Assert.Equal(session.SessionId, sent.Str("sessionId"));
        Assert.Equal("Completed", sent.Str("outcome"));
        Assert.Equal("Sunny in Paris.", sent.Str("reply"));
        Assert.Equal(280, sent.GetProperty("usage").GetProperty("totalTokens").GetInt64());

        var ended = await host.WaitForEventAsync(Ns, "turns", e => e.Str("kind") == "turn_completed");
        Assert.Equal(sent.Str("turnId"), ended.Str("turnId"));
        Assert.Equal("Completed", ended.Str("outcome"));
        Assert.Equal(250, ended.GetProperty("inputTokens").GetInt64());
        Assert.Equal(30, ended.GetProperty("outputTokens").GetInt64());
        Assert.Equal(280, ended.GetProperty("totalTokens").GetInt64());
        Assert.True(ended.GetProperty("durationMs").GetDouble() >= 0);

        var turn = (await host.ReadStreamAsync(Ns, "turns")).Where(e => e.Str("turnId") == sent.Str("turnId")).ToList();
        Assert.Equal(["turn_started", "tool_call", "tool_result", "turn_completed"], turn.Select(e => e.Str("kind")));
        Assert.Equal("Weather in Paris?", turn[0].Str("text"));
        Assert.Equal("Typed", turn[0].Str("outcome"));
        Assert.Equal("get_weather", turn[1].Str("tool"));
        Assert.Contains("Paris", turn[1].Str("text"));
        Assert.Equal("c1", turn[2].Str("callId"));
        Assert.Equal("Sunny in Paris", turn[2].Str("text"));
        Assert.False(turn[2].GetProperty("isError").GetBoolean());

        var requests = (await host.ReadStreamAsync(Ns, "turns")).Where(e => e.Str("kind") == "request").ToList();
        Assert.Equal(2, requests.Count);
        Assert.All(requests, r => Assert.Equal(Model, r.Str("model")));
        Assert.All(requests, r => Assert.Equal("ok", r.Str("outcome")));
        Assert.Equal([110L, 170L], requests.Select(r => r.GetProperty("totalTokens").GetInt64()));
        Assert.Equal("tools: get_weather", requests[0].Str("text"));

        var status = await host.CallAsync(Ns, "status");
        Assert.Equal(2, status.GetProperty("requests").GetInt32());
        Assert.Equal(280, status.GetProperty("totalTokens").GetInt64());
        Assert.Equal("InjectedChatClientProvider", status.Str("chatClientProvider"));
        Assert.True(status.GetProperty("chatClientRegistered").GetBoolean());

        var listed = Assert.Single((await host.CallAsync(Ns, "sessions")).EnumerateArray());
        Assert.Equal(280, listed.GetProperty("usage").GetProperty("totalTokens").GetInt64());
    }

    [Fact]
    public async Task Messages_ReturnsTheConversation_WithToolCallsAndResults()
    {
        chat.Reply(Call("c1", "get_weather", new() { ["city"] = "Oslo" }), Usage(10, 1));
        chat.Reply(Text("Snowing in Oslo."), Usage(20, 2));
        await using var host = Start();
        await using var session = await host.Services.GetRequiredService<IAiSessionManager>().Start();
        await host.CallAsync(Ns, "send", new { text = "Weather in Oslo?" });

        var page = await host.CallAsync(Ns, "messages", new { sessionId = session.SessionId });

        var messages = page.GetProperty("messages").EnumerateArray().ToList();
        Assert.Equal("User", messages[0].Str("role"));
        Assert.Equal("Weather in Oslo?", messages[0].Str("text"));
        Assert.Contains(messages, m => m.TryGetProperty("toolCalls", out var calls) && calls.ValueKind == JsonValueKind.Array
            && calls.EnumerateArray().Any(c => c.Str("name") == "get_weather" && c.Str("arguments")!.Contains("Oslo")));
        Assert.Contains(messages, m => m.TryGetProperty("toolResults", out var results) && results.ValueKind == JsonValueKind.Array
            && results.EnumerateArray().Any(r => r.Str("result") == "Snowing in Oslo"));
        Assert.Equal("Snowing in Oslo.", messages[^1].Str("text"));
        Assert.Equal("Assistant", messages[^1].Str("role"));
    }

    [Fact]
    public async Task Send_RefusesWhileATurnIsRunning_AndInterruptStopsIt()
    {
        var gate = new TaskCompletionSource();
        chat.ReplyGated(gate, Text("Let me think"));
        await using var host = Start();
        await using var session = await host.Services.GetRequiredService<IAiSessionManager>().Start();

        // The app sends; the model is still answering.
        var turn = session.Send(AiInput.Text("Tell me a long story", MessageSource.Typed));
        await host.WaitForEventAsync(Ns, "turns", e => e.Str("kind") == "turn_started");

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "send", new { text = "Hello?" }));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);

        var interrupted = await host.CallAsync(Ns, "interrupt", new { spokenText = "Let me" });
        Assert.Equal(turn.TurnId, interrupted.Str("turnId"));

        var result = await turn.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(AiTurnOutcome.Interrupted, result.Outcome);
        var ended = await host.WaitForEventAsync(Ns, "turns", e => e.Str("kind") == "turn_interrupted");
        Assert.Equal("Interrupted", ended.Str("outcome"));
        Assert.Equal(1, chat.Requests);
    }

    [Fact]
    public async Task Interrupt_WithNoTurnRunning_Conflicts()
    {
        await using var host = Start();
        await using var session = await host.Services.GetRequiredService<IAiSessionManager>().Start();

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "interrupt"));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
    }

    [Fact]
    public async Task AFailingModel_IsRecordedOnTheTurnAndTheRequest()
    {
        chat.Throw(new InvalidOperationException("model is down"));
        await using var host = Start();
        await using var session = await host.Services.GetRequiredService<IAiSessionManager>().Start();

        var sent = await host.CallAsync(Ns, "send", new { text = "Hi" });

        Assert.Equal("Failed", sent.Str("outcome"));
        Assert.Equal("InvalidOperationException: model is down", sent.Str("error"));
        var failed = await host.WaitForEventAsync(Ns, "turns", e => e.Str("kind") == "turn_failed");
        Assert.Equal("InvalidOperationException: model is down", failed.Str("error"));
        var request = await host.WaitForEventAsync(Ns, "turns", e => e.Str("kind") == "request");
        Assert.Equal("error", request.Str("outcome"));
        Assert.Equal(1, (await host.CallAsync(Ns, "status")).GetProperty("failedRequests").GetInt32());
    }

    [Fact]
    public async Task WithNoChatClientRegistered_TheTurnFails_AndTheFeedSaysWhy()
    {
        await using var host = Start(registerChatClient: false);
        await using var session = await host.Services.GetRequiredService<IAiSessionManager>().Start();

        var status = await host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("chatClientRegistered").GetBoolean());

        var sent = await host.CallAsync(Ns, "send", new { text = "Hi" });
        Assert.Equal("Failed", sent.Str("outcome"));
        Assert.Contains("IChatClient", sent.Str("error"));

        var request = await host.WaitForEventAsync(Ns, "turns", e => e.Str("kind") == "request");
        Assert.Equal("getting a chat client", request.Str("text"));
        Assert.Contains("IChatClient", request.Str("error"));
    }

    [Fact]
    public async Task Send_WithNoLiveSession_SaysSo()
    {
        await using var host = Start();

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "send", new { text = "Hi" }));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);

        var missing = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "send", new { text = "Hi", sessionId = "nope" }));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Send_ToADisposedSession_ForgetsIt()
    {
        await using var host = Start();
        var session = await host.Services.GetRequiredService<IAiSessionManager>().Start();
        await session.DisposeAsync();

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "send", new { text = "Hi" }));

        Assert.Equal(HttpStatusCode.Gone, ex.StatusCode);
        Assert.Equal(0, (await host.CallAsync(Ns, "sessions")).GetArrayLength());
        GC.KeepAlive(session);
    }

    [Fact]
    public async Task Sessions_AreHeldWeakly()
    {
        await using var host = Start();
        await StartAndReleaseSession(host.Services);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.Equal(0, (await host.CallAsync(Ns, "sessions")).GetArrayLength());
        Assert.Equal(0, (await host.CallAsync(Ns, "status")).GetProperty("liveSessions").GetInt32());
    }

    [Fact]
    public async Task WithoutVoice_VoiceToolsSayItIsNotRegistered()
    {
        await using var host = Start();

        var status = await host.CallAsync(Ns, "status");
        var voice = status.GetProperty("voice");
        Assert.False(voice.GetProperty("registered").GetBoolean());
        Assert.Contains("not registered", voice.Str("note"));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "push_to_talk"));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
        ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "stop_speaking"));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
    }

    [Fact]
    public async Task VoiceNotAttached_PushToTalkSaysSo()
    {
        await using var host = Start(withVoice: true);

        var status = await host.CallAsync(Ns, "status");
        Assert.True(status.GetProperty("voice").GetProperty("registered").GetBoolean());
        Assert.Equal("Off", status.GetProperty("voice").Str("state"));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "push_to_talk"));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
    }

    [Fact]
    public async Task Voice_PushToTalk_ThenSpeech_RunsAVoiceTurn_AndTheVoiceFeedFollowsIt()
    {
        chat.Reply(Text("It is sunny. "), Text("Take a hat!"), Usage(30, 8));
        await using var host = Start(withVoice: true);
        await using var session = await host.Services.GetRequiredService<IAiSessionManager>().Start();
        var voice = host.Services.GetRequiredService<IVoiceConversation>();
        await voice.Attach(session, new VoiceOptions
        {
            Interruption = InterruptionMode.Off,
            Acknowledgement = AiAcknowledgement.Full,
            EchoSettleWindow = TimeSpan.FromMilliseconds(20),
            FollowUpTimeout = TimeSpan.FromSeconds(5)
        });

        var pressed = await host.CallAsync(Ns, "push_to_talk");
        Assert.Equal(session.SessionId, pressed.Str("sessionId"));
        await host.WaitForEventAsync(Ns, "voice", e => e.Str("kind") == "state" && e.Str("state") == "Listening");
        stt.Level(0.4);   // levels are off by default

        stt.Final("what's the weather");

        await host.WaitForEventAsync(Ns, "voice", e => e.Str("kind") == "speaking" && e.Str("text") == "Take a hat!");
        var final = await host.WaitForEventAsync(Ns, "voice", e => e.Str("kind") == "final");
        Assert.Equal("what's the weather", final.Str("text"));
        await host.WaitForEventAsync(Ns, "voice", e => e.Str("kind") == "latency" && e.GetProperty("durationMs").GetDouble() >= 0);
        await host.WaitForEventAsync(Ns, "voice", e => e.Str("kind") == "state" && e.Str("state") == "Thinking");
        Assert.Equal(["It is sunny.", "Take a hat!"], tts.Spoken);

        var started = await host.WaitForEventAsync(Ns, "turns", e => e.Str("kind") == "turn_started");
        Assert.Equal("Voice", started.Str("outcome"));
        Assert.Equal("what's the weather", started.Str("text"));
        await host.WaitForEventAsync(Ns, "turns", e => e.Str("kind") == "turn_completed");

        var status = await host.CallAsync(Ns, "status");
        var voiceStatus = status.GetProperty("voice");
        Assert.Equal(session.SessionId, voiceStatus.Str("sessionId"));
        Assert.Equal("Off", voiceStatus.GetProperty("options").Str("interruption"));
        var listed = Assert.Single((await host.CallAsync(Ns, "sessions")).EnumerateArray());
        Assert.True(listed.GetProperty("voiceAttached").GetBoolean());

        var stopped = await host.CallAsync(Ns, "stop_speaking");
        Assert.NotNull(stopped.Str("state"));
        await voice.Detach();
        Assert.DoesNotContain(await host.ReadStreamAsync(Ns, "voice"), e => e.Str("kind") == "level");
    }

    [Fact]
    public async Task VoiceLevels_WhenOn_AreThrottled()
    {
        await using var host = Start(o =>
        {
            o.CaptureAudioLevels = true;
            o.AudioLevelInterval = TimeSpan.FromHours(1);
        }, withVoice: true);
        await using var session = await host.Services.GetRequiredService<IAiSessionManager>().Start();
        var voice = host.Services.GetRequiredService<IVoiceConversation>();
        await voice.Attach(session, new VoiceOptions());
        // The plugin follows voice once the agent starts it; its first event is the current state.
        await host.WaitForEventAsync(Ns, "voice", e => e.Str("kind") == "state");

        for (var i = 0; i < 50; i++)
            stt.Level(i / 50.0);

        await host.WaitForEventAsync(Ns, "voice", e => e.Str("kind") == "level");
        await voice.Detach();
        Assert.Single(await host.ReadStreamAsync(Ns, "voice"), e => e.Str("kind") == "level");
    }

    [Fact]
    public async Task CaptureContentOff_KeepsNamesAndTimings_ButNotWhatWasSaid()
    {
        chat.Reply(Call("c1", "get_weather", new() { ["city"] = "Rome" }), Usage(5, 1));
        chat.Reply(Text("Hot in Rome."), Usage(6, 2));
        await using var host = Start(o => o.CaptureContent = false);
        await using var session = await host.Services.GetRequiredService<IAiSessionManager>().Start();

        var sent = await host.CallAsync(Ns, "send", new { text = "Weather in Rome?" });

        Assert.Null(sent.Str("reply"));
        await host.WaitForEventAsync(Ns, "turns", e => e.Str("kind") == "turn_completed");
        var events = await host.ReadStreamAsync(Ns, "turns");
        Assert.All(events.Where(e => e.Str("kind") != "request"), e => Assert.Null(e.Str("text")));
        Assert.Equal("get_weather", events.Single(e => e.Str("kind") == "tool_call").Str("tool"));
    }

    [Fact]
    public async Task Clear_EmptiesTheFeedsAndTotals()
    {
        chat.Reply(Text("Hi!"), Usage(1, 1));
        await using var host = Start();
        await using var session = await host.Services.GetRequiredService<IAiSessionManager>().Start();
        await host.CallAsync(Ns, "send", new { text = "Hello" });
        await host.WaitForEventAsync(Ns, "turns", e => e.Str("kind") == "turn_completed");

        await host.CallAsync(Ns, "clear");

        Assert.Empty(await host.ReadStreamAsync(Ns, "turns"));
        var status = await host.CallAsync(Ns, "status");
        Assert.Equal(0, status.GetProperty("requests").GetInt32());
        Assert.Equal(0, status.GetProperty("totalTokens").GetInt64());
    }

    [Fact]
    public void Registering_BeforeAddShinyAiConversation_Throws()
    {
        var services = new ServiceCollection();

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddShinyAiConversationDevFlow());
        Assert.Contains("AddShinyAiConversation()", ex.Message);
    }

    [Fact]
    public void Registering_Twice_WrapsOnce()
    {
        var services = new ServiceCollection();
        services.AddShinyAiConversation();
        services.AddShinyAiConversationDevFlow().AddShinyAiConversationDevFlow();

        Assert.Single(services, d => d.ServiceType == typeof(IChatClientProvider));
        Assert.Single(services, d => d.ServiceType == typeof(ISessionInterceptor) && d.ImplementationInstance?.GetType().Name == "DevFlowSessionInterceptor");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static async Task StartAndReleaseSession(IServiceProvider services)
    {
        var session = await services.GetRequiredService<IAiSessionManager>().Start();
        await session.DisposeAsync();
    }

    PluginHost Start(Action<AiConversationDevFlowOptions>? configure = null, bool withVoice = false, bool registerChatClient = true)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        if (registerChatClient)
            services.AddSingleton<IChatClient>(chat);

        services.AddShinyAiConversation(o => o
            .ConfigureMemory(m => m with { Enabled = false })
            .AddTool(AIFunctionFactory.Create((string city) => city switch
            {
                "Oslo" => "Snowing in Oslo",
                "Rome" => "Hot in Rome",
                _ => $"Sunny in {city}"
            }, "get_weather", "Gets the weather for a city")));

        if (withVoice)
        {
            // On a device AddSpeechServices registers the platform services; the fakes stand in for them.
            services.TryAddSingleton<ISpeechToTextService>(stt);
            services.TryAddSingleton<ITextToSpeechService>(tts);
            services.AddShinyAiConversationVoice(v => v.SetSoundProvider<SilentSounds>());
        }

        // What the app adds in a debug build. The agent finds the plugin in the services.
        services.AddShinyAiConversationDevFlow(configure);

        return PluginHost.Start(services.BuildServiceProvider());
    }
}
