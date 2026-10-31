namespace Shiny.Speech.MauiDevFlow;

/// <summary>Options for the Shiny.Speech DevFlow plugin.</summary>
public sealed class SpeechDevFlowOptions
{
    /// <summary>How many events the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>
    /// Start with simulation on, so speech recognition never touches the microphone and the
    /// <c>simulate_speech</c> tool supplies what the user "says". Useful for simulator builds.
    /// </summary>
    public bool Simulate { get; set; }

    /// <summary>
    /// Record microphone and speaker levels in the event feed. Off by default: levels arrive many times a
    /// second and would push everything else out of the buffer.
    /// </summary>
    public bool CaptureLevels { get; set; }

    /// <summary>With <see cref="CaptureLevels"/> on, the shortest gap between two level events from the same source.</summary>
    public TimeSpan LevelInterval { get; set; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Recognized and spoken text longer than this many characters is cut.</summary>
    public int MaxTextLength { get; set; } = 2048;
}
