# Shiny.Speech.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for [Shiny.Speech](https://github.com/shinyorg/shinyplatform).
While a .NET MAUI app runs, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can see what the
app hears and says, and an AI agent can talk to a voice app running on a simulator, where there is no
microphone or recognizer.

```csharp
#if DEBUG
builder.Services.AddShinySpeechDevFlow();
builder.AddMauiDevFlowAgent();
#endif
```

| Tool | |
|---|---|
| `status` | Recognizer and synthesizer in use, supported, listening, speaking, last permission answer, simulation on or off |
| `voices` | Text-to-speech voices, optionally for one culture |
| `speak` | Makes the app say something through its text-to-speech service (changes app state) |
| `stop` | Stops speaking, and with `recognizer=true` stops listening (changes app state) |
| `simulate` | Turns simulation on or off (changes app state) |
| `simulate_speech` | Delivers text to the app's recognition handlers as if the user said it: partial or final, with confidence |
| `simulate_keyword` | Raises the app's keyword handlers, e.g. a wake word |
| `simulate_error` | Raises a recognition error |
| `clear` | Empties the plugin's feed |

The `events` stream has one event per result (partial and final), keyword, error, listening started and
stopped, permission answer, and text-to-speech start and finish with the duration and outcome. Simulated
input is marked `simulated`.

```bash
maui devflow extensions watch org.shiny.speech events
```

MCP tools: `ext_speech_status`, `ext_speech_voices`, `ext_speech_speak`, `ext_speech_stop`,
`ext_speech_simulate`, `ext_speech_simulate_speech`, `ext_speech_simulate_keyword`,
`ext_speech_simulate_error`, `ext_speech_clear`, `ext_speech_events`.

## Talking to a voice app on a simulator

```bash
maui devflow extensions call org.shiny.speech simulate '{"enabled":true}'
# tap the app's microphone button, then:
maui devflow extensions call org.shiny.speech simulate_speech '{"text":"what is the weather","isFinal":false}'
maui devflow extensions call org.shiny.speech simulate_speech '{"text":"what is the weather in Paris"}'
```

With simulation on, the app's `Start` and `Stop` calls succeed without touching the microphone and only
change `IsListening`, `RequestAccess` answers `Available`, and `IsSupported` is true. The simulation tools
raise the same `ResultReceived`, `KeywordHeard` and `Error` events a recognizer would, so `ListenUntilSilence`,
`WaitListenForKeywords` and Shiny.AiConversation.Voice run unchanged. As on the devices, a final result that
contains a keyword passed to `Start` also raises `KeywordHeard`. Each simulation tool reports whether the app
was listening and how many handlers received the input, so an agent can tell when the app was not ready.

Simulation can be on from startup with `AddShinySpeechDevFlow(o => o.Simulate = true)`. Turning it off while
the app is listening starts the real recognizer with the app's last options, and the other way round.

Text-to-speech still plays while simulating, since simulators have a synthesizer. Where the platform has none,
speaking completes at once and is recorded.

## Registration order

`AddShinySpeechDevFlow` can come before or after `AddSpeechServices`. It registers the platform services the
same way `AddSpeechToText` and `AddTextToSpeech` do (with `TryAdd`), then wraps whichever recognizer and
synthesizer are registered. A replacement registered with `AddSingleton`, such as a Shiny.Speech.Cloud
provider, must come **before** this call. One added after it replaces the wrapper: the plugin then logs a
warning, publishes an `observing` event, `status` reports `wrapped: false`, recognition is still recorded, and
the simulation tools refuse with 409.

The wrappers are singletons, as the Shiny.Speech services are. If the app's recognizer cannot be created
(for example, Shiny is not initialized on Android), the wrapper reports why in `status`, and `Start` fails
with that reason unless simulation is on.

## Audio levels

Microphone and speaker levels arrive many times a second, so they are left out by default. Turn them on with
`o.CaptureLevels = true`; each source then records at most one level per `o.LevelInterval` (250 ms). The
app's own level handlers still get every sample.

Recognized and spoken text is cut to 2,048 characters (`o.MaxTextLength`).
