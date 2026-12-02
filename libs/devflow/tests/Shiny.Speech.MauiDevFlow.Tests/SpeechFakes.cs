using System.Globalization;
using Shiny.Speech;

namespace Shiny.MauiDevFlow.Tests;

/// <summary>Stands in for the platform recognizer that AddSpeechToText registers on a device.</summary>
public class FakeSpeechToText : ISpeechToTextService
{
    public List<SpeechRecognitionOptions?> Starts { get; } = [];
    public int Stops { get; private set; }

    public bool IsSupported => true;
    public bool IsListening { get; private set; }
    public bool IsInputAnalysisSupported => true;

    public event EventHandler<SpeechRecognitionResult>? ResultReceived;
    public event EventHandler<string>? KeywordHeard;
    public event EventHandler<SpeechRecognitionError>? Error;
    public event EventHandler<double>? InputLevelChanged;

    public Task<AccessState> RequestAccess() => Task.FromResult(AccessState.Available);

    public Task Start(SpeechRecognitionOptions? options = null)
    {
        Starts.Add(options);
        IsListening = true;
        return Task.CompletedTask;
    }

    public Task Stop()
    {
        Stops++;
        IsListening = false;
        return Task.CompletedTask;
    }

    public void Hear(string text, bool isFinal = true) => ResultReceived?.Invoke(this, new SpeechRecognitionResult(text, isFinal, 0.9f));
    public void Keyword(string keyword) => KeywordHeard?.Invoke(this, keyword);
    public void Fail(string message) => Error?.Invoke(this, new SpeechRecognitionError(message));
    public void Level(double level) => InputLevelChanged?.Invoke(this, level);
}

/// <summary>Stands in for the platform synthesizer that AddTextToSpeech registers on a device.</summary>
public class FakeTextToSpeech : ITextToSpeechService
{
    public List<(string Text, TextToSpeechOptions? Options)> Spoken { get; } = [];
    public int StopCalls { get; private set; }
    public TimeSpan SpeakTime { get; set; } = TimeSpan.FromMilliseconds(20);
    public List<VoiceInfo> Voices { get; } =
    [
        new("ava", "Ava", new CultureInfo("en-US")),
        new("liam", "Liam", new CultureInfo("en-GB")),
        new("lea", "Léa", new CultureInfo("fr-FR"))
    ];

    public bool IsSupported => true;
    public bool IsSpeaking { get; private set; }
    public bool CanSynthesizeToStream => false;
    public bool IsPlayerAnalysisSupported => false;
#pragma warning disable CS0067 // the interface requires it; the fake never raises it
    public event EventHandler<double>? AudioLevelChanged;
#pragma warning restore CS0067

    public Task<IReadOnlyList<VoiceInfo>> GetVoicesAsync(CultureInfo? culture = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<VoiceInfo>>(Voices.Where(v => culture is null || v.Culture.Name == culture.Name).ToList());

    public async Task SpeakAsync(string text, TextToSpeechOptions? options = null, CancellationToken cancellationToken = default)
    {
        lock (Spoken)
            Spoken.Add((text, options));
        IsSpeaking = true;
        try
        {
            await Task.Delay(SpeakTime, cancellationToken);
        }
        finally
        {
            IsSpeaking = false;
        }
    }

    public Task StopAsync()
    {
        StopCalls++;
        return Task.CompletedTask;
    }

    public Task<Stream> SynthesizeToStreamAsync(string text, TextToSpeechOptions? options = null, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
}

/// <summary>A cloud-style recognizer an app registers with AddSingleton.</summary>
public class CloudSpeechToText : FakeSpeechToText;
