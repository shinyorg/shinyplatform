namespace Shiny.AiConversation.MauiDevFlow;

/// <summary>Options for the Shiny.AiConversation DevFlow plugin.</summary>
public sealed class AiConversationDevFlowOptions
{
    /// <summary>How many events each stream keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 1000;

    /// <summary>
    /// Include what was said in events and tool results: user messages, replies, tool arguments and results,
    /// and transcripts. Turn this off if conversations carry data you don't want leaving the app, even in a
    /// debug build; events then keep only names, timings and token counts.
    /// </summary>
    public bool CaptureContent { get; set; } = true;

    /// <summary>Text longer than this many characters is cut: messages, tool arguments and results, transcripts.</summary>
    public int MaxTextLength { get; set; } = 1000;

    /// <summary>
    /// Record voice audio levels in the <c>voice</c> stream. Off by default: levels arrive many times a second
    /// and would push everything else out of the buffer.
    /// </summary>
    public bool CaptureAudioLevels { get; set; }

    /// <summary>With <see cref="CaptureAudioLevels"/> on, the shortest gap between two level events.</summary>
    public TimeSpan AudioLevelInterval { get; set; } = TimeSpan.FromMilliseconds(250);
}
