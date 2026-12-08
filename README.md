# Shiny Platform

Every Shiny library, the [shinylib.net](https://www.shinylib.net) docs and the Shiny AI skills, in one repo. Each library
has its own readme in its folder, and versions and releases on its own.

**[Documentation](https://www.shinylib.net)** · **[Blog](https://www.shinylib.net/blog/)** ·
**[AI skills](skills/README.md)** · **[Contributing / agents](AGENTS.md)** · **[Releasing](RELEASING.md)**

## Libraries

| Library | Code | Docs |
|---|---|---|
| Shiny (BLE, GPS, push, jobs, notifications, …) | [`libs/shiny`](libs/shiny) | [docs](https://www.shinylib.net/client/core/) |
| Actors | [`libs/actors`](libs/actors) | [docs](https://www.shinylib.net/actors/) |
| AppDeviceBridge | [`libs/appdevicebridge`](libs/appdevicebridge) | [docs](https://www.shinylib.net/appdevicebridge/) |
| Aspire (Orleans, Gluetun, tunnels) | [`libs/aspire`](libs/aspire) | [docs](https://www.shinylib.net/aspire/orleans/) |
| ASP.NET | [`libs/aspnet`](libs/aspnet) | [docs](https://www.shinylib.net/aspnet/) |
| Controls (MAUI + Blazor) | [`libs/controls`](libs/controls) | [docs](https://www.shinylib.net/controls/) |
| Conversions (documents, images, movies) | [`libs/conversions`](libs/conversions) | [docs](https://www.shinylib.net/conversions/) |
| DocumentDb | [`libs/documentdb`](libs/documentdb) | [docs](https://www.shinylib.net/documentdb/) |
| EF Core extensions | [`libs/efcore`](libs/efcore) | [docs](https://www.shinylib.net/efcore/) |
| Extensions (DI, reflector, serialization, stores) | [`libs/extensions`](libs/extensions) | [DI](https://www.shinylib.net/di/) · [reflector](https://www.shinylib.net/reflector/) · [serialization](https://www.shinylib.net/serialization/) · [stores](https://www.shinylib.net/stores/) |
| Firebase (push, Firestore) | [`libs/firebase`](libs/firebase) | [push](https://www.shinylib.net/client/push/) · [Firestore](https://www.shinylib.net/documentdb/firestore-mobile/) |
| Health | [`libs/health`](libs/health) | [docs](https://www.shinylib.net/health/) |
| HTTP server | [`libs/httpserver`](libs/httpserver) | [docs](https://www.shinylib.net/httpserver/) |
| Hubs (BLE + Universal) | [`libs/hubs`](libs/hubs) | [docs](https://www.shinylib.net/universalhubs/) |
| Localization generator | [`libs/localizegen`](libs/localizegen) | [docs](https://www.shinylib.net/localizegen/) |
| MAUI platforms (tvOS, web, Skia) | [`libs/mauiplatforms`](libs/mauiplatforms) | [docs](https://www.shinylib.net/mauiplatforms/) |
| MAUI Shell | [`libs/mauishell`](libs/mauishell) | [docs](https://www.shinylib.net/mauishell/) |
| Mediator | [`libs/mediator`](libs/mediator) | [docs](https://www.shinylib.net/mediator/) |
| MSBuild permissions | [`libs/msbuildpermissions`](libs/msbuildpermissions) | [docs](https://www.shinylib.net/permissions/) |
| Music | [`libs/music`](libs/music) | [docs](https://www.shinylib.net/music/) |
| OBD | [`libs/obd`](libs/obd) | [docs](https://www.shinylib.net/obd/) |
| Push extensions (server) | [`libs/pushextensions`](libs/pushextensions) | [docs](https://www.shinylib.net/extensions-push/) |
| Recognition intelligence (face, voice, documents) | [`libs/recogintelligence`](libs/recogintelligence) | [face](https://www.shinylib.net/faceintelligence/) · [voice](https://www.shinylib.net/voiceintelligence/) · [documents](https://www.shinylib.net/documentintelligence/) |
| Speech, AI conversation, audio | [`libs/speech`](libs/speech) | [speech](https://www.shinylib.net/speech/) · [AI conversation](https://www.shinylib.net/aiconversation/) · [audio](https://www.shinylib.net/audio/) |

## Playgrounds

Live samples running in the browser:

- [Controls](https://www.shinylib.net/samples/controls/)
- [Shiny](https://www.shinylib.net/samples/shiny/) (BLE, GPS, push, HTTP transfers)
- [Mediator](https://www.shinylib.net/samples/mediator/)
- [Speech and AI conversation](https://www.shinylib.net/samples/speech/)
- [MAUI on the web](https://www.shinylib.net/samples/mauiplatforms/)
- [MAUI drawn by Skia (web)](https://www.shinylib.net/samples/mauiplatforms/skia/)

## Elsewhere in the repo

| Path | What |
|---|---|
| [`docs/`](docs) | The shinylib.net site |
| [`skills/`](skills) | The `shiny` AI skills plugin; install it with `claude plugin marketplace add shinyorg/shinyplatform` |
| [`shinyplatform.slnx`](shinyplatform.slnx) | One solution for everything; `<library>.slnf` (and `<library>.build.slnf`, what CI builds) filter it to one library |
| [`.agents/`](.agents) | Library notes, CI and release guide, blog post rules |
| [`.github/workflows/`](.github/workflows) | CI for every library, the docs and the skills |

## License

[MIT](LICENSE)
