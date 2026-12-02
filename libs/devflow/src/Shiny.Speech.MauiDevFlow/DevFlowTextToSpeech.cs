using System.Diagnostics;
using System.Globalization;

namespace Shiny.Speech.MauiDevFlow;

/// <summary>
/// Wraps the app's <see cref="ITextToSpeechService"/> to record what it says and how long that takes; the
/// service itself has no start or finish events.
/// </summary>
/// <remarks>
/// The wrapped service is null where Shiny.Speech has no synthesizer. Speaking then completes at once
/// with simulation on, and throws otherwise.
/// </remarks>
sealed class DevFlowTextToSpeech : ITextToSpeechService
{
    readonly ITextToSpeechService? inner;
    readonly SpeechDevFlowRecorder recorder;
    int speaking;

    public DevFlowTextToSpeech(ITextToSpeechService? inner, SpeechDevFlowRecorder recorder)
    {
        this.inner = inner;
        this.recorder = recorder;
        if (inner is not null)
        {
            inner.AudioLevelChanged += (_, level) =>
            {
                recorder.Level(input: false, level);
                AudioLevelChanged?.Invoke(this, level);
            };
        }
    }

    /// <summary>The app's own synthesizer, or null when there is none.</summary>
    public ITextToSpeechService? Inner => inner;

    public bool IsSupported => inner?.IsSupported ?? recorder.Simulating;

    public bool IsSpeaking => Volatile.Read(ref speaking) > 0 || (inner?.IsSpeaking ?? false);

    public bool CanSynthesizeToStream => inner?.CanSynthesizeToStream ?? false;

    public bool IsPlayerAnalysisSupported => inner?.IsPlayerAnalysisSupported ?? false;

    public event EventHandler<double>? AudioLevelChanged;

    public Task<IReadOnlyList<VoiceInfo>> GetVoicesAsync(CultureInfo? culture = null, CancellationToken cancellationToken = default)
        => inner?.GetVoicesAsync(culture, cancellationToken) ?? Task.FromResult<IReadOnlyList<VoiceInfo>>([]);

    public async Task SpeakAsync(string text, TextToSpeechOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (inner is null && !recorder.Simulating)
            throw new InvalidOperationException(NoSynthesizer());

        recorder.Publish("speak_started", text, simulated: inner is null);
        var started = Stopwatch.GetTimestamp();
        Interlocked.Increment(ref speaking);
        try
        {
            if (inner is not null)
                await inner.SpeakAsync(text, options, cancellationToken).ConfigureAwait(false);
            recorder.Spoken("speak_finished", text, Stopwatch.GetElapsedTime(started), null);
        }
        catch (Exception ex)
        {
            recorder.Spoken("speak_finished", text, Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
        finally
        {
            Interlocked.Decrement(ref speaking);
        }
    }

    public async Task StopAsync()
    {
        recorder.Publish("speak_stopped");
        if (inner is not null)
            await inner.StopAsync().ConfigureAwait(false);
    }

    public async Task<Stream> SynthesizeToStreamAsync(string text, TextToSpeechOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (inner is null)
            throw new NotSupportedException(NoSynthesizer());

        var started = Stopwatch.GetTimestamp();
        try
        {
            var stream = await inner.SynthesizeToStreamAsync(text, options, cancellationToken).ConfigureAwait(false);
            recorder.Spoken("synthesized", text, Stopwatch.GetElapsedTime(started), null);
            return stream;
        }
        catch (Exception ex)
        {
            recorder.Spoken("synthesized", text, Stopwatch.GetElapsedTime(started), ex);
            throw;
        }
    }

    string NoSynthesizer()
        => recorder.SynthesizerError is { } reason
            ? $"The text-to-speech service could not be created ({reason})."
            : "No text-to-speech service is available on this platform.";
}
