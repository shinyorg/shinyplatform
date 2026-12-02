using System.Text.RegularExpressions;

namespace Shiny.Speech.MauiDevFlow;

/// <summary>
/// Wraps the app's <see cref="ISpeechToTextService"/> so the plugin sees what it hears, and so recognition
/// can be simulated: with simulation on, <see cref="Start"/> and <see cref="Stop"/> only flip
/// <see cref="IsListening"/>, and the simulation tools raise the same events a recognizer would.
/// </summary>
/// <remarks>
/// The wrapped service is null where Shiny.Speech has no recognizer (plain .NET, or a registration
/// that failed); the service then only works with simulation on.
/// </remarks>
sealed class DevFlowSpeechToText : ISpeechToTextService
{
    readonly ISpeechToTextService? inner;
    readonly SpeechDevFlowRecorder recorder;
    readonly Lock gate = new();
    SpeechRecognitionOptions? lastOptions;
    bool simulatedListening;

    EventHandler<SpeechRecognitionResult>? resultReceived;
    EventHandler<string>? keywordHeard;
    EventHandler<SpeechRecognitionError>? error;

    public DevFlowSpeechToText(ISpeechToTextService? inner, SpeechDevFlowRecorder recorder)
    {
        this.inner = inner;
        this.recorder = recorder;
        if (inner is null)
            return;

        inner.ResultReceived += (_, result) => Raise(result, simulated: false);
        inner.KeywordHeard += (_, keyword) => RaiseKeyword(keyword, simulated: false);
        inner.Error += (_, e) => RaiseError(e, simulated: false);
        inner.InputLevelChanged += (_, level) =>
        {
            recorder.Level(input: true, level);
            InputLevelChanged?.Invoke(this, level);
        };
    }

    /// <summary>The app's own recognizer, or null when there is none.</summary>
    public ISpeechToTextService? Inner => inner;

    public bool IsSupported => recorder.Simulating || (inner?.IsSupported ?? false);

    public bool IsListening
    {
        get
        {
            lock (gate)
                return recorder.Simulating ? simulatedListening : inner?.IsListening ?? false;
        }
    }

    public bool IsInputAnalysisSupported => !recorder.Simulating && (inner?.IsInputAnalysisSupported ?? false);

    public event EventHandler<SpeechRecognitionResult> ResultReceived
    {
        add => resultReceived += value;
        remove => resultReceived -= value;
    }

    public event EventHandler<string> KeywordHeard
    {
        add => keywordHeard += value;
        remove => keywordHeard -= value;
    }

    public event EventHandler<SpeechRecognitionError> Error
    {
        add => error += value;
        remove => error -= value;
    }

    public event EventHandler<double>? InputLevelChanged;

    /// <summary>How many handlers the app has on <see cref="ResultReceived"/>: zero means nobody hears a simulated result.</summary>
    public int ResultSubscribers => resultReceived?.GetInvocationList().Length ?? 0;

    public async Task<AccessState> RequestAccess()
    {
        AccessState access;
        if (recorder.Simulating)
            access = AccessState.Available;
        else if (inner is null)
            access = AccessState.NotSupported;
        else
            access = await inner.RequestAccess().ConfigureAwait(false);

        recorder.LastAccess = access;
        recorder.Publish("access", access.ToString(), recorder.Simulating);
        return access;
    }

    public async Task Start(SpeechRecognitionOptions? options = null)
    {
        bool simulated;
        lock (gate)
        {
            lastOptions = options;
            simulated = recorder.Simulating;
            if (simulated)
                simulatedListening = true;
        }

        if (!simulated)
        {
            if (inner is null)
                throw new InvalidOperationException(NoRecognizer());
            await inner.Start(options).ConfigureAwait(false);
        }

        recorder.Publish("listening_started", DescribeOptions(options), simulated);
    }

    public async Task Stop()
    {
        bool simulated;
        lock (gate)
        {
            simulated = recorder.Simulating;
            if (simulated)
                simulatedListening = false;
        }

        if (!simulated && inner is not null)
            await inner.Stop().ConfigureAwait(false);

        recorder.Publish("listening_stopped", null, simulated);
    }

    /// <summary>
    /// Turns simulation on or off. Listening carries over: a recognizer that was listening is stopped and
    /// simulated listening takes its place, and the other way round.
    /// </summary>
    public async Task SetSimulation(bool on)
    {
        bool wasListening;
        SpeechRecognitionOptions? options;
        lock (gate)
        {
            if (recorder.Simulating == on)
                return;

            wasListening = on ? inner?.IsListening ?? false : simulatedListening;
            options = lastOptions;
            recorder.Simulating = on;
            simulatedListening = on && wasListening;
        }

        recorder.Publish(on ? "simulation_on" : "simulation_off");
        if (!wasListening || inner is null)
            return;

        if (on)
            await inner.Stop().ConfigureAwait(false);
        else
            await inner.Start(options).ConfigureAwait(false);
    }

    /// <summary>
    /// Raises <see cref="ResultReceived"/> as if the recognizer heard <paramref name="text"/>. Like the
    /// platform recognizers, a final result that contains one of the keywords passed to
    /// <see cref="Start"/> also raises <see cref="KeywordHeard"/>.
    /// </summary>
    /// <returns>The keyword that was raised, if any.</returns>
    public string? Simulate(string text, bool isFinal, float? confidence)
    {
        Raise(new SpeechRecognitionResult(text, isFinal, confidence), simulated: true);
        if (!isFinal)
            return null;

        string[]? keywords;
        lock (gate)
            keywords = lastOptions?.Keywords;
        if (keywords is not { Length: > 0 })
            return null;

        var pattern = $@"\b({string.Join("|", keywords.Select(Regex.Escape))})\b";
        var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success)
            return null;

        RaiseKeyword(match.Value, simulated: true);
        return match.Value;
    }

    public void SimulateKeyword(string keyword) => RaiseKeyword(keyword, simulated: true);

    public void SimulateError(string message) => RaiseError(new SpeechRecognitionError(message), simulated: true);

    void Raise(SpeechRecognitionResult result, bool simulated)
    {
        recorder.Result(result, simulated);
        resultReceived?.Invoke(this, result);
    }

    void RaiseKeyword(string keyword, bool simulated)
    {
        recorder.Publish("keyword", keyword, simulated);
        keywordHeard?.Invoke(this, keyword);
    }

    void RaiseError(SpeechRecognitionError e, bool simulated)
    {
        recorder.Error(e, simulated);
        error?.Invoke(this, e);
    }

    string NoRecognizer()
        => recorder.RecognizerError is { } reason
            ? $"The speech recognizer could not be created ({reason}). Turn on DevFlow speech simulation to run without it."
            : "No speech recognizer is available on this platform. Turn on DevFlow speech simulation to run without it.";

    static string? DescribeOptions(SpeechRecognitionOptions? options)
    {
        if (options is null)
            return null;

        var parts = new List<string>();
        if (options.Culture is { } culture)
            parts.Add(culture.Name);
        if (options.Keywords is { Length: > 0 } keywords)
            parts.Add("keywords: " + string.Join(", ", keywords));
        return parts.Count == 0 ? null : string.Join("; ", parts);
    }
}
