using System.Globalization;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shiny.Speech;
using Shiny.Speech.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

public class SpeechPluginTests
{
    const string Ns = SpeechDevFlowExtension.ExtensionNamespace;

    readonly FakeSpeechToText stt = new();
    readonly FakeTextToSpeech tts = new();

    [Fact]
    public async Task SimulateSpeech_ReachesTheAppsResultHandler_AndTheFeed()
    {
        await using var host = Start();
        var speech = host.Services.GetRequiredService<ISpeechToTextService>();
        var heard = new List<SpeechRecognitionResult>();
        speech.ResultReceived += (_, result) => heard.Add(result);
        await speech.Start();

        var delivery = await host.CallAsync(Ns, "simulate_speech", new { text = "turn on the lights", confidence = 0.8 });

        var result = Assert.Single(heard);
        Assert.Equal("turn on the lights", result.Text);
        Assert.True(result.IsFinal);
        Assert.Equal(0.8f, result.Confidence);
        Assert.True(delivery.GetProperty("listening").GetBoolean());
        Assert.Equal(1, delivery.GetProperty("resultHandlers").GetInt32());
        Assert.Null(delivery.Str("note"));

        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "result");
        Assert.Equal("turn on the lights", evt.Str("text"));
        Assert.True(evt.GetProperty("simulated").GetBoolean());
        Assert.True(evt.GetProperty("isFinal").GetBoolean());
    }

    [Fact]
    public async Task SimulateSpeech_SaysWhenTheAppIsNotListening()
    {
        await using var host = Start();

        var delivery = await host.CallAsync(Ns, "simulate_speech", new { text = "hello?" });

        Assert.False(delivery.GetProperty("listening").GetBoolean());
        Assert.Equal(0, delivery.GetProperty("resultHandlers").GetInt32());
        Assert.NotNull(delivery.Str("note"));
    }

    [Fact]
    public async Task Simulation_MakesStartAndStopNoOps_SoTheAppsListeningFlowRunsOnSimulatedSpeech()
    {
        await using var host = Start();
        var speech = host.Services.GetRequiredService<ISpeechToTextService>();

        var state = await host.CallAsync(Ns, "simulate", new { enabled = true });
        Assert.True(state.GetProperty("simulating").GetBoolean());

        // What a voice app does: listen until the user finishes a sentence.
        var listening = speech.ListenUntilSilence(new SpeechRecognitionOptions { Culture = new CultureInfo("en-US") });
        await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "listening_started");
        Assert.True(speech.IsListening);

        await host.CallAsync(Ns, "simulate_speech", new { text = "what's the", isFinal = false });
        await host.CallAsync(Ns, "simulate_speech", new { text = "what's the weather" });

        Assert.Equal("what's the weather", await listening.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.False(speech.IsListening);
        Assert.Empty(stt.Starts);
        Assert.Equal(0, stt.Stops);

        var started = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "listening_started");
        Assert.True(started.GetProperty("simulated").GetBoolean());
        Assert.Equal("en-US", started.Str("text"));
        await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "result" && e.GetProperty("isFinal").GetBoolean() == false);
        await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "listening_stopped" && e.GetProperty("simulated").GetBoolean());
    }

    [Fact]
    public async Task Simulation_ReportsAccessAndSupport_WithoutAsking()
    {
        await using var host = Start(o => o.Simulate = true);
        var speech = host.Services.GetRequiredService<ISpeechToTextService>();

        Assert.Equal(AccessState.Available, await speech.RequestAccess());
        Assert.True(speech.IsSupported);

        var status = await host.CallAsync(Ns, "status");
        Assert.True(status.GetProperty("simulating").GetBoolean());
        Assert.Equal("Available", status.GetProperty("recognizer").Str("access"));
    }

    [Fact]
    public async Task TurningSimulationOff_HandsListeningBackToTheRecognizer()
    {
        await using var host = Start(o => o.Simulate = true);
        var speech = host.Services.GetRequiredService<ISpeechToTextService>();
        var options = new SpeechRecognitionOptions { Keywords = ["shiny"] };
        await speech.Start(options);
        Assert.Empty(stt.Starts);

        var state = await host.CallAsync(Ns, "simulate", new { enabled = false });

        Assert.False(state.GetProperty("simulating").GetBoolean());
        Assert.True(state.GetProperty("listening").GetBoolean());
        Assert.Same(options, Assert.Single(stt.Starts));
        Assert.True(speech.IsListening);
    }

    [Fact]
    public async Task SimulatedFinalResult_ContainingAKeyword_RaisesKeywordHeard_LikeTheRecognizer()
    {
        await using var host = Start(o => o.Simulate = true);
        var speech = host.Services.GetRequiredService<ISpeechToTextService>();

        var waiting = speech.WaitListenForKeywords(["hey shiny"], TimeSpan.FromSeconds(10));
        await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "listening_started");

        var delivery = await host.CallAsync(Ns, "simulate_speech", new { text = "Hey Shiny what time is it" });

        Assert.Equal("Hey Shiny", delivery.Str("keyword"));
        Assert.Equal("Hey Shiny", await waiting.WaitAsync(TimeSpan.FromSeconds(5)));
        await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "keyword" && e.Str("text") == "Hey Shiny");
    }

    [Fact]
    public async Task SimulateKeyword_RaisesTheAppsKeywordHandler()
    {
        await using var host = Start();
        var speech = host.Services.GetRequiredService<ISpeechToTextService>();
        var keywords = new List<string>();
        speech.KeywordHeard += (_, keyword) => keywords.Add(keyword);

        await host.CallAsync(Ns, "simulate_keyword", new { keyword = "computer" });

        Assert.Equal(["computer"], keywords);
        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "keyword");
        Assert.True(evt.GetProperty("simulated").GetBoolean());
    }

    [Fact]
    public async Task SimulateError_RaisesTheAppsErrorHandler()
    {
        await using var host = Start();
        var speech = host.Services.GetRequiredService<ISpeechToTextService>();
        var errors = new List<string>();
        speech.Error += (_, e) => errors.Add(e.Message);

        await host.CallAsync(Ns, "simulate_error", new { message = "network lost" });

        Assert.Equal(["network lost"], errors);
        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "error");
        Assert.Equal("network lost", evt.Str("error"));
    }

    [Fact]
    public async Task RealRecognition_IsRecorded_AndStillReachesTheApp()
    {
        await using var host = Start();
        var speech = host.Services.GetRequiredService<ISpeechToTextService>();
        var heard = new List<string>();
        speech.ResultReceived += (_, result) => heard.Add(result.Text);

        await speech.Start(new SpeechRecognitionOptions { Culture = new CultureInfo("fr-FR"), Keywords = ["bonjour"] });
        stt.Hear("bon", isFinal: false);
        stt.Hear("bonjour tout le monde");
        stt.Keyword("bonjour");
        stt.Fail("mic busy");
        await speech.Stop();

        Assert.Equal(["bon", "bonjour tout le monde"], heard);
        Assert.Single(stt.Starts);
        Assert.Equal(1, stt.Stops);

        var events = await host.ReadStreamAsync(Ns, "events");
        Assert.Equal(
            ["listening_started", "result", "result", "keyword", "error", "listening_stopped"],
            events.Select(e => e.Str("kind")));
        Assert.All(events, e => Assert.False(e.GetProperty("simulated").GetBoolean()));
        Assert.Equal("fr-FR; keywords: bonjour", events[0].Str("text"));
        Assert.Equal(0.9f, events[2].GetProperty("confidence").GetSingle());
    }

    [Fact]
    public async Task Speak_SpeaksThroughTheApp_AndRecordsStartAndFinishWithDuration()
    {
        await using var host = Start();
        tts.SpeakTime = TimeSpan.FromMilliseconds(50);

        var result = await host.CallAsync(Ns, "speak", new { text = "Good morning", culture = "en-GB", voiceId = "liam", rate = 1.5 });

        var (text, options) = Assert.Single(tts.Spoken);
        Assert.Equal("Good morning", text);
        Assert.Equal("liam", options!.Voice!.Id);
        Assert.Equal(1.5f, options.SpeechRate);
        Assert.True(result.GetProperty("durationMs").GetDouble() >= 40);

        var events = await host.ReadStreamAsync(Ns, "events");
        Assert.Equal(["speak_started", "speak_finished"], events.Select(e => e.Str("kind")));
        Assert.Equal("Good morning", events[1].Str("text"));
        Assert.Equal("ok", events[1].Str("outcome"));
        Assert.True(events[1].GetProperty("durationMs").GetDouble() >= 40);
    }

    [Fact]
    public async Task Speak_RejectsAnUnknownVoice()
    {
        await using var host = Start();

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "speak", new { text = "hi", voiceId = "nobody" }));

        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        Assert.Empty(tts.Spoken);
    }

    [Fact]
    public async Task Stop_StopsSpeaking_AndOptionallyListening()
    {
        await using var host = Start();
        var speech = host.Services.GetRequiredService<ISpeechToTextService>();
        await speech.Start();

        await host.CallAsync(Ns, "stop");
        Assert.Equal(1, tts.StopCalls);
        Assert.True(speech.IsListening);

        await host.CallAsync(Ns, "stop", new { recognizer = true });
        Assert.Equal(2, tts.StopCalls);
        Assert.False(speech.IsListening);

        var kinds = (await host.ReadStreamAsync(Ns, "events")).Select(e => e.Str("kind")).ToList();
        Assert.Equal(2, kinds.Count(k => k == "speak_stopped"));
        Assert.Contains("listening_stopped", kinds);
    }

    [Fact]
    public async Task SpeechTheAppMakes_IsRecordedToo_IncludingCancellation()
    {
        await using var host = Start();
        var speaker = host.Services.GetRequiredService<ITextToSpeechService>();
        tts.SpeakTime = TimeSpan.FromSeconds(30);

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => speaker.SpeakAsync("a very long story", cancellationToken: cts.Token));

        var finished = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "speak_finished");
        Assert.Equal("cancelled", finished.Str("outcome"));
        Assert.Null(finished.Str("error"));
    }

    [Fact]
    public async Task Voices_CanBeFilteredByCulture()
    {
        await using var host = Start();

        var all = await host.CallAsync(Ns, "voices");
        Assert.Equal(3, all.GetArrayLength());

        var french = await host.CallAsync(Ns, "voices", new { culture = "fr-FR" });
        var voice = Assert.Single(french.EnumerateArray());
        Assert.Equal("lea", voice.Str("id"));
        Assert.Equal("fr-FR", voice.Str("culture"));
    }

    [Fact]
    public async Task Status_ReportsImplementationsListeningAndSpeaking()
    {
        await using var host = Start();
        await host.Services.GetRequiredService<ISpeechToTextService>().Start();

        var status = await host.CallAsync(Ns, "status");

        var recognizer = status.GetProperty("recognizer");
        Assert.Equal(nameof(FakeSpeechToText), recognizer.Str("implementation"));
        Assert.True(recognizer.GetProperty("supported").GetBoolean());
        Assert.True(recognizer.GetProperty("listening").GetBoolean());
        Assert.Null(recognizer.Str("access"));
        Assert.Equal(nameof(FakeTextToSpeech), status.GetProperty("synthesizer").Str("implementation"));
        Assert.False(status.GetProperty("simulating").GetBoolean());
        Assert.True(status.GetProperty("wrapped").GetBoolean());
    }

    [Fact]
    public async Task RegisteredBeforeTheLibrary_TheAppStillGetsTheWrapper()
    {
        // Plain .NET has no platform recognizer, so the wrapper has nothing inside and only simulation works.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddShinySpeechDevFlow();
        services.AddSpeechServices();
        await using var host = PluginHost.Start(services.BuildServiceProvider());
        var speech = host.Services.GetRequiredService<ISpeechToTextService>();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => speech.Start());
        Assert.Contains("simulation", ex.Message);
        Assert.False(speech.IsSupported);

        await host.CallAsync(Ns, "simulate");
        var listening = speech.ListenUntilSilence();
        await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "listening_started");
        await host.CallAsync(Ns, "simulate_speech", new { text = "it works" });
        Assert.Equal("it works", await listening.WaitAsync(TimeSpan.FromSeconds(5)));

        var status = await host.CallAsync(Ns, "status");
        Assert.Null(status.GetProperty("recognizer").Str("implementation"));
        Assert.True(status.GetProperty("wrapped").GetBoolean());
    }

    [Fact]
    public async Task ARecognizerRegisteredAfterThePlugin_IsObserved_ButCannotBeSimulated()
    {
        var cloud = new CloudSpeechToText();
        await using var host = Start(extraAfter: s => s.AddSingleton<ISpeechToTextService>(cloud));

        var status = await host.CallAsync(Ns, "status");
        Assert.False(status.GetProperty("wrapped").GetBoolean());
        Assert.Equal(nameof(CloudSpeechToText), status.GetProperty("recognizer").Str("implementation"));

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "simulate_speech", new { text = "hi" }));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);

        // The agent starts the plugin in the background; it announces that it is observing.
        var observing = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "observing");
        Assert.Equal(nameof(CloudSpeechToText), observing.Str("text"));

        cloud.Hear("from the cloud");
        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "result");
        Assert.Equal("from the cloud", evt.Str("text"));
    }

    [Fact]
    public async Task ACloudRecognizerRegisteredBeforeThePlugin_IsWrapped()
    {
        var cloud = new CloudSpeechToText();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSpeechServices();
        services.AddSingleton<ISpeechToTextService>(cloud);
        services.AddShinySpeechDevFlow();
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        await host.Services.GetRequiredService<ISpeechToTextService>().Start();

        Assert.Single(cloud.Starts);
        var status = await host.CallAsync(Ns, "status");
        Assert.Equal(nameof(CloudSpeechToText), status.GetProperty("recognizer").Str("implementation"));
        Assert.True(status.GetProperty("wrapped").GetBoolean());
    }

    [Fact]
    public async Task Levels_AreOffByDefault()
    {
        await using var host = Start();

        stt.Level(0.5);
        await host.CallAsync(Ns, "simulate_keyword", new { keyword = "marker" });

        var kinds = (await host.ReadStreamAsync(Ns, "events")).Select(e => e.Str("kind"));
        Assert.Equal(["keyword"], kinds);
    }

    [Fact]
    public async Task Levels_WhenOn_AreThrottled_ButStillReachTheApp()
    {
        await using var host = Start(o =>
        {
            o.CaptureLevels = true;
            o.LevelInterval = TimeSpan.FromHours(1);
        });
        var speech = host.Services.GetRequiredService<ISpeechToTextService>();
        var received = 0;
        speech.InputLevelChanged += (_, _) => received++;

        for (var i = 0; i < 100; i++)
            stt.Level(i / 100.0);

        Assert.Equal(100, received);
        var levels = (await host.ReadStreamAsync(Ns, "events")).Where(e => e.Str("kind") == "input_level").ToList();
        var level = Assert.Single(levels);
        Assert.Equal(0, level.GetProperty("level").GetDouble());
    }

    [Fact]
    public async Task Clear_EmptiesTheFeed()
    {
        await using var host = Start();
        await host.CallAsync(Ns, "simulate_keyword", new { keyword = "x" });
        await host.WaitForEventAsync(Ns, "events", _ => true);

        await host.CallAsync(Ns, "clear");

        Assert.Empty(await host.ReadStreamAsync(Ns, "events"));
    }

    [Fact]
    public void Registering_Twice_WrapsOnce()
    {
        var services = new ServiceCollection();
        services.TryAddSingleton<ISpeechToTextService>(new FakeSpeechToText());
        services.AddShinySpeechDevFlow().AddShinySpeechDevFlow();

        Assert.Single(services, d => d.ServiceType == typeof(ISpeechToTextService));
        Assert.Single(services, d => d.ServiceType == typeof(SpeechDevFlowRecorder));
        using var provider = services.BuildServiceProvider();
        var speech = provider.GetRequiredService<ISpeechToTextService>();
        Assert.Equal("DevFlowSpeechToText", speech.GetType().Name);
    }

    PluginHost Start(Action<SpeechDevFlowOptions>? configure = null, Action<IServiceCollection>? extraAfter = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();

        // On a device AddSpeechServices registers the platform services with TryAdd; the fakes stand in for them.
        services.TryAddSingleton<ISpeechToTextService>(stt);
        services.TryAddSingleton<ITextToSpeechService>(tts);
        services.AddSpeechServices();

        // What the app adds in a debug build. The agent finds the plugin in the services.
        services.AddShinySpeechDevFlow(configure);
        extraAfter?.Invoke(services);

        return PluginHost.Start(services.BuildServiceProvider());
    }
}
