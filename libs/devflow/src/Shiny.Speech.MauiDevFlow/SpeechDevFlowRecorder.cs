using System.Diagnostics;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.Speech.MauiDevFlow;

/// <summary>
/// Records what the app hears and says. A singleton from app startup, so speech before the DevFlow agent
/// starts is kept. It also holds the simulation switch the speech-to-text decorator reads.
/// </summary>
public sealed class SpeechDevFlowRecorder
{
    long lastInputLevel;
    long lastOutputLevel;
    volatile bool simulating;

    internal SpeechDevFlowRecorder(SpeechDevFlowOptions options)
    {
        Options = options;
        simulating = options.Simulate;
        Events = new DevFlowEventStream<SpeechEvent>(options.Capacity);
    }

    internal SpeechDevFlowOptions Options { get; }

    /// <summary>Speech recognition and text-to-speech activity, oldest first.</summary>
    public DevFlowEventStream<SpeechEvent> Events { get; }

    /// <summary>True while simulation is on: recognition is fed by the simulation tools, not the microphone.</summary>
    internal bool Simulating
    {
        get => simulating;
        set => simulating = value;
    }

    /// <summary>The last answer to <c>RequestAccess</c>, from the app or the plugin.</summary>
    internal AccessState? LastAccess { get; set; }

    /// <summary>Why the registered speech-to-text service could not be created, if it failed.</summary>
    internal string? RecognizerError { get; set; }

    /// <summary>Why the registered text-to-speech service could not be created, if it failed.</summary>
    internal string? SynthesizerError { get; set; }

    internal void Publish(string kind, string? text = null, bool simulated = false) => Events.Publish(new SpeechEvent(
        kind,
        Truncate(text),
        null,
        null,
        simulated,
        null,
        null,
        null,
        null));

    internal void Result(SpeechRecognitionResult result, bool simulated) => Events.Publish(new SpeechEvent(
        "result",
        Truncate(result.Text),
        result.IsFinal,
        result.Confidence,
        simulated,
        null,
        null,
        null,
        null));

    internal void Error(SpeechRecognitionError error, bool simulated) => Events.Publish(new SpeechEvent(
        "error",
        null,
        null,
        null,
        simulated,
        null,
        null,
        null,
        error.Exception is null ? error.Message : $"{error.Message} ({Describe.Error(error.Exception)})"));

    internal void Spoken(string kind, string text, TimeSpan elapsed, Exception? exception) => Events.Publish(new SpeechEvent(
        kind,
        Truncate(text),
        null,
        null,
        false,
        Describe.Milliseconds(elapsed),
        null,
        exception switch
        {
            null => "ok",
            OperationCanceledException => "cancelled",
            _ => "error"
        },
        exception is OperationCanceledException ? null : Describe.Error(exception)));

    /// <summary>Records a level when capture is on and the last one from the same source is old enough.</summary>
    internal void Level(bool input, double level)
    {
        if (!Options.CaptureLevels)
            return;

        ref var last = ref input ? ref lastInputLevel : ref lastOutputLevel;
        var now = Stopwatch.GetTimestamp();
        var previous = Interlocked.Read(ref last);
        if (previous != 0 && Stopwatch.GetElapsedTime(previous, now) < Options.LevelInterval)
            return;
        if (Interlocked.CompareExchange(ref last, now, previous) != previous)
            return;

        Events.Publish(new SpeechEvent(input ? "input_level" : "output_level", null, null, null, false, null, Math.Round(level, 3), null, null));
    }

    internal void Clear() => Events.Clear();

    string? Truncate(string? text)
        => text is null || text.Length <= Options.MaxTextLength ? text : text[..Options.MaxTextLength] + "…";
}

/// <summary>One thing the app heard or said.</summary>
/// <param name="Kind">
/// <c>result</c>, <c>keyword</c>, <c>error</c>, <c>listening_started</c>, <c>listening_stopped</c>,
/// <c>access</c>, <c>simulation_on</c>, <c>simulation_off</c>, <c>speak_started</c>, <c>speak_finished</c>,
/// <c>speak_stopped</c>, <c>synthesized</c>, <c>input_level</c>, <c>output_level</c>, or <c>observing</c> when a
/// recognizer registered after the plugin replaced its wrapper and is only observed.
/// </param>
/// <param name="Text">Recognized or spoken text, the keyword, or a detail such as the culture or access state.</param>
/// <param name="IsFinal">For results, whether the recognizer considers the utterance finished.</param>
/// <param name="Confidence">For results, the recognizer's confidence, when it reports one.</param>
/// <param name="Simulated">True when the event came from a simulation tool rather than the microphone.</param>
/// <param name="DurationMs">For text-to-speech, how long speaking or synthesizing took.</param>
/// <param name="Level">For level events, the level from 0 to 1.</param>
/// <param name="Outcome">For text-to-speech, <c>ok</c>, <c>cancelled</c> or <c>error</c>.</param>
/// <param name="Error">The error message.</param>
public sealed record SpeechEvent(
    string Kind,
    string? Text,
    bool? IsFinal,
    float? Confidence,
    bool Simulated,
    double? DurationMs,
    double? Level,
    string? Outcome,
    string? Error);
