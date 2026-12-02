using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Speech.MauiDevFlow;

/// <summary>
/// DevFlow plugin for Shiny.Speech. Registered by
/// <see cref="SpeechDevFlowServiceCollectionExtensions.AddShinySpeechDevFlow"/>.
/// </summary>
public sealed class SpeechDevFlowExtension(SpeechDevFlowRecorder recorder, IServiceProvider services)
    : DevFlowExtension(
        ExtensionNamespace,
        "Shiny.Speech: what the app hears and says (recognition results, keywords, errors, text-to-speech with durations), its voices, and a simulation mode so an AI agent can talk to a voice app on a simulator without a microphone.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.speech";

    const string Category = "speech";

    ISpeechToTextService? observed;
    EventHandler<SpeechRecognitionResult>? onResult;
    EventHandler<string>? onKeyword;
    EventHandler<SpeechRecognitionError>? onError;

    /// <summary>Tools are published to MCP as <c>ext_speech_*</c>.</summary>
    public override string? ToolPrefix => "speech";

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "status",
            "Speech recognition and text-to-speech state: whether each is supported and which implementation the app uses, whether the app is listening or speaking, the last microphone permission answer, and whether simulation is on.",
            "GET",
            "/status",
            Tool.Sync(_ => GetStatus()),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "voices",
            "Text-to-speech voices available to the app, optionally only those for one culture.",
            "GET",
            "/voices",
            async request =>
            {
                if (!TryGetCulture(request, out var culture, out var invalid))
                    return invalid;

                var voices = await Synthesizer().GetVoicesAsync(culture, request.CancellationToken).ConfigureAwait(false);
                return DevFlowResponse.Json(voices.Select(v => new VoiceSummary(v.Id, v.Name, v.Culture?.Name)));
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "culture": { "type": "string", "description": "A culture name such as en-US. Omit for every voice." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "speak",
            "Makes the app speak text aloud through its text-to-speech service, as the app itself would. Waits until speaking finishes unless wait=false.",
            "POST",
            "/speak",
            Speak,
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "required": ["text"],
                  "properties": {
                    "text": { "type": "string" },
                    "culture": { "type": "string", "description": "A culture name such as en-US." },
                    "voiceId": { "type": "string", "description": "A voice id from the voices tool." },
                    "rate": { "type": "number", "description": "Speech rate; 1 is normal." },
                    "pitch": { "type": "number", "description": "Pitch; 1 is normal." },
                    "volume": { "type": "number", "description": "Volume from 0 to 1." },
                    "wait": { "type": "boolean", "description": "Wait until speaking finishes. Defaults to true." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "stop",
            "Stops the app speaking. Pass recognizer=true to also stop speech recognition.",
            "POST",
            "/stop",
            async request =>
            {
                await Synthesizer().StopAsync().ConfigureAwait(false);
                if (request.GetBool("recognizer"))
                    await Recognizer().Stop().ConfigureAwait(false);
                return DevFlowResponse.Ok("Stopped");
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "recognizer": { "type": "boolean", "description": "Also stop speech recognition." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "simulate",
            "Turns speech simulation on or off. With it on, the app's calls to start and stop speech recognition succeed without touching the microphone, so a voice app runs on a simulator or emulator with no recognizer, and simulate_speech supplies what the user says. Use this before talking to a voice app as an AI agent.",
            "POST",
            "/simulate",
            async request =>
            {
                if (Simulator() is not { } recognizer)
                    return NotDecorated();

                await recognizer.SetSimulation(request.GetBool("enabled", true)).ConfigureAwait(false);
                return DevFlowResponse.Json(new SimulationState(recorder.Simulating, recognizer.IsListening));
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "enabled": { "type": "boolean", "description": "True to simulate, false to use the real recognizer again. Defaults to true." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "simulate_speech",
            "Speaks to the app: delivers text to its speech recognition handlers exactly as if the user had said it. This is how an AI agent talks to a voice app on a simulator; turn simulation on first if the device has no recognizer. Send isFinal=false for partial results while the user is still talking, then the full sentence with isFinal=true. A final result that contains a keyword the app is listening for also raises the keyword. The result says whether the app was listening and how many handlers received it.",
            "POST",
            "/simulate-speech",
            request =>
            {
                if (Simulator() is not { } recognizer)
                    return Task.FromResult(NotDecorated());
                if (request.GetString("text") is not { } text)
                    return Task.FromResult(DevFlowResponse.Error("text is required"));

                var keyword = recognizer.Simulate(text, request.GetBool("isFinal", true), request.GetFloat("confidence"));
                return Task.FromResult(DevFlowResponse.Json(Delivery(recognizer, keyword)));
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "required": ["text"],
                  "properties": {
                    "text": { "type": "string", "description": "What the user says." },
                    "isFinal": { "type": "boolean", "description": "False for a partial result while the user is still talking. Defaults to true." },
                    "confidence": { "type": "number", "description": "Recognizer confidence from 0 to 1." }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "simulate_keyword",
            "Makes the app hear a keyword or wake word, raising its keyword handlers as if the recognizer had spotted it. Lets an AI agent wake a voice app on a simulator.",
            "POST",
            "/simulate-keyword",
            request =>
            {
                if (Simulator() is not { } recognizer)
                    return Task.FromResult(NotDecorated());
                if (request.GetString("keyword") is not { } keyword)
                    return Task.FromResult(DevFlowResponse.Error("keyword is required"));

                recognizer.SimulateKeyword(keyword);
                return Task.FromResult(DevFlowResponse.Json(Delivery(recognizer, keyword)));
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "required": ["keyword"],
                  "properties": {
                    "keyword": { "type": "string" }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "simulate_error",
            "Raises a speech recognition error in the app, to test how it handles a failed or interrupted recognizer.",
            "POST",
            "/simulate-error",
            request =>
            {
                if (Simulator() is not { } recognizer)
                    return Task.FromResult(NotDecorated());

                recognizer.SimulateError(request.GetString("message") ?? "Simulated recognition error");
                return Task.FromResult(DevFlowResponse.Ok("Raised"));
            },
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "message": { "type": "string" }
                  }
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "clear",
            "Empties the plugin's event feed. Speech services are not affected.",
            "POST",
            "/clear",
            _ =>
            {
                recorder.Clear();
                return Task.FromResult(DevFlowResponse.Ok("Cleared"));
            },
            annotations: Tool.Housekeeping(Category));

        builder.MapStream(
            "events",
            "What the app hears and says as it happens: partial and final recognition results, keywords, errors, listening started and stopped, text-to-speech start and finish with duration, and (when enabled) throttled audio levels. Simulated input is marked.",
            recorder.Events,
            ["kind", "text", "isFinal", "confidence", "simulated", "durationMs", "outcome", "error"]);
    }

    /// <summary>
    /// When a replacement registered after the plugin took the wrapper's place, the plugin can't simulate,
    /// but it still records what the app's recognizer hears.
    /// </summary>
    protected override Task StartAsync(IDevFlowExtensionContext context, CancellationToken cancellationToken)
    {
        var recognizer = TryGet<ISpeechToTextService>();
        if (recognizer is null or DevFlowSpeechToText)
            return Task.CompletedTask;

        context.Logger.LogWarning(
            "The app's ISpeechToTextService ({Implementation}) was registered after AddShinySpeechDevFlow, so the plugin can only observe it, not simulate speech.",
            recognizer.GetType().Name);
        onResult = (_, result) => recorder.Result(result, simulated: false);
        onKeyword = (_, keyword) => recorder.Publish("keyword", keyword);
        onError = (_, e) => recorder.Error(e, simulated: false);
        recognizer.ResultReceived += onResult;
        recognizer.KeywordHeard += onKeyword;
        recognizer.Error += onError;
        observed = recognizer;
        recorder.Publish("observing", Describe.TypeName(recognizer.GetType()));
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override Task StopAsync(CancellationToken cancellationToken)
    {
        if (observed is { } recognizer)
        {
            recognizer.ResultReceived -= onResult;
            recognizer.KeywordHeard -= onKeyword;
            recognizer.Error -= onError;
            observed = null;
        }
        return Task.CompletedTask;
    }

    internal SpeechStatus GetStatus()
    {
        var recognizer = TryGet<ISpeechToTextService>();
        var synthesizer = TryGet<ITextToSpeechService>();
        var wrapped = recognizer as DevFlowSpeechToText;
        var wrappedSynthesizer = synthesizer as DevFlowTextToSpeech;

        return new SpeechStatus(
            new RecognizerStatus(
                Implementation(recognizer, wrapped?.Inner),
                recognizer?.IsSupported ?? false,
                recognizer?.IsListening ?? false,
                recorder.LastAccess?.ToString(),
                wrapped?.ResultSubscribers,
                recorder.RecognizerError),
            new SynthesizerStatus(
                Implementation(synthesizer, wrappedSynthesizer?.Inner),
                synthesizer?.IsSupported ?? false,
                synthesizer?.IsSpeaking ?? false,
                synthesizer?.CanSynthesizeToStream ?? false,
                recorder.SynthesizerError),
            recorder.Simulating,
            (recognizer is null or DevFlowSpeechToText) && (synthesizer is null or DevFlowTextToSpeech),
            recorder.Options.CaptureLevels,
            recorder.Events.LastSequence);
    }

    async Task<DevFlowResponse> Speak(DevFlowRequest request)
    {
        if (request.GetString("text") is not { } text)
            return DevFlowResponse.Error("text is required");
        if (!TryGetCulture(request, out var culture, out var invalid))
            return invalid;

        var synthesizer = Synthesizer();
        var options = new TextToSpeechOptions { Culture = culture };
        if (request.GetString("voiceId") is { } voiceId)
        {
            var voices = await synthesizer.GetVoicesAsync(culture, request.CancellationToken).ConfigureAwait(false);
            if (voices.FirstOrDefault(v => v.Id == voiceId) is not { } voice)
                return DevFlowResponse.Error($"No voice with id {voiceId}. Use the voices tool to list them.", 404);
            options = options with { Voice = voice };
        }
        if (request.GetFloat("rate") is { } rate)
            options = options with { SpeechRate = rate };
        if (request.GetFloat("pitch") is { } pitch)
            options = options with { Pitch = pitch };
        if (request.GetFloat("volume") is { } volume)
            options = options with { Volume = volume };

        if (!request.GetBool("wait", true))
        {
            // The plugin's decorator records how it ends.
            _ = Task.Run(() => synthesizer.SpeakAsync(text, options, CancellationToken.None));
            return DevFlowResponse.Ok("Speaking");
        }

        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        await synthesizer.SpeakAsync(text, options, request.CancellationToken).ConfigureAwait(false);
        return DevFlowResponse.Json(new SpeakResult(true, Describe.Milliseconds(System.Diagnostics.Stopwatch.GetElapsedTime(started))));
    }

    DevFlowSpeechToText? Simulator() => TryGet<ISpeechToTextService>() as DevFlowSpeechToText;

    ISpeechToTextService Recognizer() => services.GetRequiredService<ISpeechToTextService>();

    ITextToSpeechService Synthesizer() => services.GetRequiredService<ITextToSpeechService>();

    T? TryGet<T>() where T : class
    {
        try
        {
            return services.GetService<T>();
        }
        catch (Exception)
        {
            // A replacement registered after the plugin failed to construct; status reports it as missing.
            return null;
        }
    }

    SimulationDelivery Delivery(DevFlowSpeechToText recognizer, string? keyword)
    {
        var listening = recognizer.IsListening;
        var subscribers = recognizer.ResultSubscribers;
        string? note = null;
        if (subscribers == 0)
            note = "Nothing in the app is handling speech results right now.";
        else if (!listening)
            note = "The app is not listening, so it may ignore this. Start listening in the app first.";
        return new SimulationDelivery(listening, subscribers, keyword, recorder.Simulating, note);
    }

    static DevFlowResponse NotDecorated() => DevFlowResponse.Error(
        "The app's ISpeechToTextService was registered after AddShinySpeechDevFlow and replaced the plugin's wrapper, so speech can't be simulated. Call AddShinySpeechDevFlow after registering it.",
        409);

    static string? Implementation(object? service, object? inner)
        => service switch
        {
            null => null,
            DevFlowSpeechToText or DevFlowTextToSpeech => inner is null ? null : Describe.TypeName(inner.GetType()),
            _ => Describe.TypeName(service.GetType())
        };

    static bool TryGetCulture(DevFlowRequest request, out CultureInfo? culture, out DevFlowResponse invalid)
    {
        culture = null;
        invalid = null!;
        if (request.GetString("culture") is not { } name)
            return true;

        try
        {
            culture = CultureInfo.GetCultureInfo(name);
            return true;
        }
        catch (CultureNotFoundException)
        {
            invalid = DevFlowResponse.Error($"Unknown culture {name}");
            return false;
        }
    }
}

static class SpeechToolParameters
{
    public static float? GetFloat(this DevFlowRequest request, string name)
        => float.TryParse(request.GetParameter(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
}

/// <summary>Result of the <c>status</c> tool.</summary>
/// <param name="Recognizer">Speech-to-text.</param>
/// <param name="Synthesizer">Text-to-speech.</param>
/// <param name="Simulating">True while recognition is simulated.</param>
/// <param name="Wrapped">
/// False when a speech service registered after the plugin replaced its wrapper: the plugin then only
/// observes recognition and cannot simulate or time speaking.
/// </param>
/// <param name="CapturingLevels">True when audio levels are recorded.</param>
/// <param name="EventsPublished">Sequence of the newest event.</param>
public sealed record SpeechStatus(
    RecognizerStatus Recognizer,
    SynthesizerStatus Synthesizer,
    bool Simulating,
    bool Wrapped,
    bool CapturingLevels,
    long EventsPublished);

/// <summary>Speech-to-text state.</summary>
/// <param name="Implementation">The app's recognizer type, or null when the platform has none.</param>
/// <param name="Supported">True when recognition works, simulated or not.</param>
/// <param name="Listening">True while the app is listening.</param>
/// <param name="Access">The last permission answer, or null when the app has not asked.</param>
/// <param name="ResultHandlers">How many handlers the app has on recognition results.</param>
/// <param name="Error">Why the recognizer could not be created, if it failed.</param>
public sealed record RecognizerStatus(string? Implementation, bool Supported, bool Listening, string? Access, int? ResultHandlers, string? Error);

/// <summary>Text-to-speech state.</summary>
/// <param name="Implementation">The app's synthesizer type, or null when the platform has none.</param>
/// <param name="Supported">True when text-to-speech works.</param>
/// <param name="Speaking">True while the app is speaking.</param>
/// <param name="CanSynthesizeToStream">True when audio can be rendered without playing it.</param>
/// <param name="Error">Why the synthesizer could not be created, if it failed.</param>
public sealed record SynthesizerStatus(string? Implementation, bool Supported, bool Speaking, bool CanSynthesizeToStream, string? Error);

/// <summary>A text-to-speech voice, from the <c>voices</c> tool.</summary>
public sealed record VoiceSummary(string Id, string Name, string? Culture);

/// <summary>Result of the <c>speak</c> tool.</summary>
public sealed record SpeakResult(bool Spoken, double DurationMs);

/// <summary>Result of the <c>simulate</c> tool.</summary>
public sealed record SimulationState(bool Simulating, bool Listening);

/// <summary>Result of the simulation tools.</summary>
/// <param name="Listening">Whether the app was listening when the input arrived.</param>
/// <param name="ResultHandlers">How many handlers the app has on recognition results.</param>
/// <param name="Keyword">The keyword raised, if any.</param>
/// <param name="Simulating">Whether simulation is on.</param>
/// <param name="Note">A hint when the app was likely not ready for the input.</param>
public sealed record SimulationDelivery(bool Listening, int ResultHandlers, string? Keyword, bool Simulating, string? Note);
