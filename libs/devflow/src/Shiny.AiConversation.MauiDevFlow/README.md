# Shiny.AiConversation.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for
[Shiny.AiConversation](https://github.com/shinyorg/shinyplatform). While a .NET MAUI app runs, the `maui devflow` CLI,
MCP clients and the DevFlow Inspector can see the app's live conversations, follow each turn's tool calls and
model requests with durations and tokens, follow the voice conversation, and send messages to the assistant.

```csharp
#if DEBUG
builder.Services.AddShinyAiConversationDevFlow();   // after AddShinyAiConversation
builder.AddMauiDevFlowAgent();
#endif
```

| Tool | |
|---|---|
| `status` | Chat client provider, whether an `IChatClient` is registered, live sessions, model requests and tokens, voice state, attached session and options |
| `sessions` | Live sessions: state, usage, context window use and pressure, pending questions, running turn, voice attached |
| `messages` | A session's recent messages with tool calls and results |
| `send` | Sends a typed message to a session and waits for the reply (changes app state) |
| `interrupt` | Interrupts the running turn (changes app state) |
| `push_to_talk` | Presses the voice conversation's push-to-talk (changes app state) |
| `stop_speaking` | Stops the voice conversation reading the reply aloud (changes app state) |
| `clear` | Empties the plugin's feeds and totals |

`messages`, `send` and `interrupt` use the most recently used session unless given a `sessionId`. `send`
refuses while a turn is running, since sending cancels it, unless `supersede` is true.

Two streams:

- `turns`: `turn_started` with the user's message and its source (typed, voice…), `tool_call` with the tool
  name and arguments, `tool_result` with the result and whether it failed, `questions`, and the end of the
  turn (`turn_completed`, `turn_interrupted` or `turn_failed`) with duration, token usage and the reply. Also
  one `request` per model request, with the model id, duration, tokens, finish reason and any tools the model
  asked for, plus `session_started`, `session_loaded` and `compacted`.
- `voice`: state changes, interim and final transcripts, each sentence spoken, interruptions with what was
  heard and what had been spoken, response latency, and errors. Audio levels are off by default; turn them on
  with `o.CaptureAudioLevels = true`, which records at most one per `o.AudioLevelInterval` (250 ms).

```bash
maui devflow extensions watch org.shiny.ai turns
maui devflow extensions call org.shiny.ai send '{"text":"What can you do?"}'
```

MCP tools: `ext_ai_status`, `ext_ai_sessions`, `ext_ai_messages`, `ext_ai_send`, `ext_ai_interrupt`,
`ext_ai_push_to_talk`, `ext_ai_stop_speaking`, `ext_ai_clear`, `ext_ai_turns_events`, `ext_ai_voice_events`.

Messages, replies, tool arguments and results, and transcripts are included, cut to 1,000 characters
(`o.MaxTextLength`). Turn that off with `AddShinyAiConversationDevFlow(o => o.CaptureContent = false)`; events
then keep names, timings and token counts only.

## Voice testing on a simulator

This plugin does not depend on the Shiny.Speech plugin. To talk to a voice conversation on a simulator, add
both: `Shiny.Speech.MauiDevFlow` simulates the recognizer, this one presses push-to-talk and shows the turn.

```csharp
#if DEBUG
builder.Services.AddShinySpeechDevFlow(o => o.Simulate = true);
builder.Services.AddShinyAiConversationDevFlow();
#endif
```

```bash
maui devflow extensions call org.shiny.ai push_to_talk
maui devflow extensions call org.shiny.speech simulate_speech '{"text":"what is on my calendar today"}'
maui devflow extensions events org.shiny.ai voice
```

Without Shiny.AiConversation.Voice registered, `status` says so and the voice tools refuse with 409. The voice
tools also need the app to have attached the conversation to a session.

## How it captures

- **Sessions and turns**: an `ISessionInterceptor`. Interceptors are a list, so it runs alongside the app's own
  whatever the order. It sees every session as it is started or loaded and holds it weakly, so the plugin
  never keeps one alive; `IAiSessionManager.Get` creates a new instance each time, and the most recently used
  one stands for its id. Before each turn it reads that turn's own events, which end with the turn.
- **Model requests**: a wrapper around the registered `IChatClientProvider`, not around `IChatClient`. Every
  request goes through the provider, so this covers an `IChatClient` registered in the container (the default
  provider), custom providers such as the GitHub Copilot or OpenAI ones that never register an `IChatClient`,
  and the requests made by the compactor and the session title generator. Wrapping `IChatClient` would miss all
  but the first. Sessions add function invocation outside the provider's client, so each round of a tool loop
  is its own request. When no `IChatClient` is registered, the turn fails as it would without the plugin, and
  the `request` event says why.
- **Voice**: `IVoiceConversation.GetEvents()`, followed from when the agent starts.

Model requests can't be attributed to a session, since the chat client isn't told which one it serves; their
`sessionId` is null.

## Registration order

Call `AddShinyAiConversationDevFlow` **after** `AddShinyAiConversation`; it throws otherwise.
`AddShinyAiConversation` and `SetChatClientProvider` register the provider with `TryAdd`, so a wrapper
registered first would stop the app's own provider from being registered. Voice can be registered before or
after.
