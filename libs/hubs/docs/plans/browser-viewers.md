# Plan: browser viewers without .NET (a JavaScript hub client)

Status: proposed, 2026-12-30. Parked: to investigate later. Driven by the scoreboard app.

## Goal

A phone runs the match (the hub host). Spectators open a page in any browser on the venue network and watch the score
live. The phone is the server, so bandwidth and battery both count. Spectators install nothing and download no .NET
runtime.

## Why not "Blazor Server on the phone"

Considered first and set aside:

- Blazor Server's circuit (`ComponentHub`) is internal to `Microsoft.AspNetCore.Components.Server`, and `blazor.web.js`
  speaks the SignalR protocol. Running it over a hub means rewriting both halves. A `Renderer` subclass (public) could
  stand in for the server half, but the browser half (the render-batch interpreter) would still have to be written.
- Blazor creates components and sets their parameters by reflection. That breaks the no-reflection rule in `src` unless
  the generator takes over component activation.
- **Bandwidth:** render diffs are bigger than the state they come from. A scoreboard change is one number. Sending
  the DOM diff for it costs several times a state push, plus the event and ack round trips.

| Viewer                                  | First load                     | Each score change      |
|-----------------------------------------|--------------------------------|------------------------|
| Blazor WebAssembly (`HttpClientTransport`) | ~2-5 MB (runtime, trimmed, compressed) | ~50 B state push |
| Blazor Server-style render diffs        | ~100-200 KB of JS              | ~200-500 B, plus round trips |
| **Static page + JS hub client (this plan)** | **~10-20 KB**              | **~30-60 B**           |
| Server-rendered HTML fragments over SSE | ~5 KB                          | ~150-400 B             |

The numbers are estimates. Measuring them is step 1 below.

The only real win from server rendering is skipping the WASM download, and a static page gets that without a renderer.

## The design

- **Host:** unchanged. The scoreboard hub runs on the phone with `HttpSseHostTransport` (and/or `HttpHostTransport`) over
  Shiny.Net.HttpServer. The same HttpServer serves the static viewer page (one HTML file and the JS client), gzip'd and
  cacheable.
- **Viewer:** the page opens the hub's SSE route, handshakes, and turns pushes into DOM updates itself. It is receive-only:
  no calls, streams, lanes, files, client calls, resume keys or pairing.
- **The app's own clients** (MAUI viewers, the scorekeeper) keep using the .NET client over any transport. Nothing changes
  for them.

### The JS client: `shiny-hubs.js` (working name)

The smallest client that speaks the HTTP wire as it is today, with no wire change:

1. `GET {SsePath}`: the first event, `line`, carries the line id. Every later event is one `WebSocketPeerConnection`
   frame in base64.
2. `POST {SsePath}/{line id}`: client frames, each a big-endian u32 length and the frame. The handshake goes here.
3. `DELETE {SsePath}/{line id}`: hang up (sent with `navigator.sendBeacon` / `keepalive` on page unload if possible).
4. **Frames** (`WebSocketPeerConnection`): `KindMessage`, `KindBatch`, `KindPart` / `KindLastPart` (reassembly, with a
   size limit), `KindAnswer`, and the `AsksForAnswer` bit. The client must answer a frame that asks, or the host's
   liveness watch and `FlightWindow` treat it as gone or stalled.
5. **Peer messages** (`PeerProtocol` v3): version, kind, varint id, varint name (text or a number from
   `PeerHandshakeReply.Names`), payload. It handles `Handshake` (send), `HandshakeReply`, `Push`, `Disconnect`,
   `HostRenamed`, and ignores the rest.
6. **Handshake:** `HubHandshake` JSON with `Serializers: ["json"]`, no `Compression` (so no Deflate in JS; if wanted
   later, `DecompressionStream("deflate-raw")` exists in browsers), no `ClientCalls`, no `ResumeKey`.
7. **Arguments:** decode push payloads the way `JsonHubSerializer` / `HubArgumentWriter` frame several arguments (to
   confirm: the multi-argument layout), and hand the app `on("ScoreChanged", (home, away) => ...)`.
8. **Reconnect:** on a dropped stream, wait with backoff and connect again with a fresh handshake. The page asks the hub for
   the current state (or the hub pushes it from `OnConnectedAsync`), because there is no resume.

Target size: under 5 KB minified and gzip'd. Plain ES modules, no build step and no dependencies.

### Hub-side guidance (docs, not code)

- Push the whole scoreboard state on connect (`OnConnectedAsync` → `Clients.Caller`), then small deltas.
- Put spectators in a group, so the scorekeeper's pushes go out once per group call.
- Mark score pushes with the delivery mode that drops superseded values, if one fits (`HubDelivery`), so a slow phone
  on bad Wi-Fi sends the latest score, not a backlog.

## Open questions to investigate

1. **Measure** first load and per-update bytes for the four rows above against a scoreboard hub, to see whether the plan
   still holds.
2. Does the SSE host expect anything from a receive-only client beyond answering `AsksForAnswer` (liveness, `Ping`)?
   How long can it go silent before the host drops it?
3. How many concurrent SSE viewers can a phone's HttpServer hold (an open request each)? iOS and Android
   background/foreground limits on the host. Is 50-200 spectators realistic? Would WebSockets (one socket each) be
   cheaper than SSE plus a POST line?
4. Browsers allow ~6 HTTP/1.1 connections per origin: fine for one SSE stream per tab. Check that
   Shiny.Net.HttpServer's HTTP/2 lifts it if a page ever needs more.
5. **Finding the phone:** browsers can't do mDNS. Spectators need a URL or a QR code (the phone's LAN address and port),
   or a tunnel for viewers off the venue network. The scoreboard app shows the QR code.
6. Should the client also do calls later (a "cheer" button)? If so, `Invoke` / `Completion` / `Error` are small additions.
   Keep the module's shape open for them.
7. **Where it lives:** a JS file packed into `Shiny.UniversalHubs.Http` as an embedded/static asset the host can serve
   at `{BasePath}/client.js`, and/or an npm package. Packing it means hosts serve the version that matches their wire.

## Work, once picked up

1. Measure (question 1). Stop here if the numbers don't support it.
2. Write the JS client against the SSE wire as it is.
3. **Hostile input:** the JS decoder gets the same rule as .NET decoders, so nothing is believed before its data is
   there and everything held has a limit. Run the recorded-conversation corruption from `HostileInputTests` against it
   under the headless browser.
4. **Tests:** extend `tests/Shiny.UniversalHubs.Browser.Host` (it already runs a headless Chromium) with a plain-JS page
   that connects, receives pushes in order, survives a host restart and hangs up.
5. `server.ServeBrowserClient()` (or an option on `HttpTransportOptions`) to serve the script. No mDNS changes.
6. A sample: a scoreboard page in `samples/`, with a QR code to the page on the host's screen.
7. The README, the skill (trigger keywords: JavaScript client, browser viewers, spectators, no WASM), the docs site
   (a page under Universal Hubs and the sidebar entry), and a release note.
8. Ask the user before choosing a version for it.
