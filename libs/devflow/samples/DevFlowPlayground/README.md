# DevFlow Playground

A .NET MAUI app that uses Mediator, HttpServer, Speech, AiConversation, Jobs and Notifications the way
an app would, with every wave 1 plugin added in debug builds. Use it to check the plugins live.

```bash
# Once: pack DevFlow, including the MAUI agent
PACK_MAUI_AGENT=1 eng/pack-maui-devflow.sh ../maui-labs

# Build, then run (-t:Run alone does not rebuild)
dotnet build samples/DevFlowPlayground -f net10.0-maccatalyst
dotnet build samples/DevFlowPlayground -f net10.0-maccatalyst -t:Run
```

On Xcode 27 add `-p:SupportedOSPlatformVersion=17.0` to both.

```bash
maui devflow extensions list
maui devflow ui tap --automationId CallServerButton
maui devflow extensions events org.shiny.httpserver requests
maui devflow extensions call org.shiny.speech simulate '{"enabled":true}'
maui devflow ui tap --automationId ListenButton
maui devflow extensions call org.shiny.speech simulate_speech '{"text":"what is the weather"}'
maui devflow extensions call org.shiny.ai send '{"text":"what is the weather?"}'
```

Each CLI process is its own DevFlow session, and a write holds the app's mutation lease for about ten
seconds, so leave a gap between write commands from separate processes (or use the MCP server, which
keeps one session).

The AI conversation uses `OfflineChatClient`, which needs no model: it calls the `get_weather` tool when
the message mentions weather and echoes otherwise. Push is not included; it needs APNs entitlements.
