# DevFlow Playground

A .NET MAUI app that uses Mediator, HttpServer, Speech, AiConversation, Jobs, Notifications, DocumentDb,
OBD (through the plugin's emulator), GPS, geofencing and HTTP transfers the way an app would, with their
plugins added in debug builds, plus the file system and SQLite plugins over the app's own storage. Use it to check the plugins live.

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
maui devflow ui tap --automationId RpmButton
maui devflow extensions call org.shiny.obd set_value '{"parameter":"rpm","value":3200}'
maui devflow extensions call org.shiny.locations simulate_reading '{"lat":43.6532,"lng":-79.3832}'
maui devflow extensions call org.shiny.files list '{"recursive":true}'
maui devflow extensions call org.shiny.sqlite databases
maui devflow extensions call org.shiny.sqlite schema '{"database":"playground.db"}'
```

Each CLI process is its own DevFlow session, and a write holds the app's mutation lease for about ten
seconds, so leave a gap between write commands from separate processes (or use the MCP server, which
keeps one session).

The AI conversation uses `OfflineChatClient`, which needs no model: it calls the `get_weather` tool when
the message mentions weather and echoes otherwise. Not included: Push (needs APNs entitlements), Shiny.Maui.Controls and Shiny.Health (no Mac Catalyst
build), Shell (needs a Shell app), BluetoothLE, Data.Sync and AppDeviceBridge.
