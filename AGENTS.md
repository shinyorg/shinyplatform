# shinyorg monorepo — Agent Guide

Every shinyorg open-source library, the documentation site (https://www.shinylib.net) and the `shiny` AI skills
plugin, in one repo: https://github.com/shinyorg/shinyplatform. Each library keeps **its own version, its own release cadence and its own NuGet packages**:
releasing one library never releases another.

**How to use this file:** the rules here apply to every change in the repo. Each library also has its own notes
(linked in the [library index](#library-index)). Read them before changing that library. Where they're more specific
than this file, they win for that library. They were written before the monorepo existed, so see
[reading library notes written before the monorepo](#reading-library-notes-written-before-the-monorepo).

## Layout

```
shinyplatform.slnx       the one solution: every library's projects, one solution folder per library
Directory.Build.props    shared defaults (package metadata, Nullable, per-library NuGet config); libraries override
nuget.config             fallback package sources for projects with no nuget.config of their own
LICENSE                  MIT, for everything in the repo
libs/<library>/          one former repo each: src/, tests/, samples/, its own build files and notes
  <library>.slnf         every project of that library (filter over shinyplatform.slnx)
  build.slnf             what CI builds and packs (where the library has one)
docs/                    shinylib.net (Astro + Starlight); notes: docs/CLAUDE.md
skills/                  the `shiny` plugin; mirrored to shinyorg/skills (the marketplace URL users install from)
.github/                 CI (workflows/<library>-*.yml, docs.yml, skills-*.yml, shared _*.yml), scripts/,
                         issue forms (one bug + feature form per library), PR template, FUNDING, CODE_OF_CONDUCT
.agents/                 reference docs this file links to
```

### Building

- **Work from inside `libs/<library>/`** and build or test that library's filter: `dotnet build <library>.slnf`
  (everything), or `dotnet build build.slnf` (what CI ships). Running from the library folder matters, because
  `global.json` is picked up from the working directory and the libraries pin different SDKs and test runners
  (Microsoft.Testing.Platform vs VSTest). So never `dotnet test` the root solution. Open `shinyplatform.slnx` in an
  IDE to work across libraries.
- **Build properties are layered.** The root `Directory.Build.props` holds only what's identical everywhere. Each
  `libs/<library>/Directory.Build.props` imports it first, then sets everything library-specific: versions, target
  frameworks, `LangVersion`, `ImplicitUsings`, MAUI version, package icon/readme/tags. Put a property in the root only
  if it's the same for every library, and check that it changes no library's effective value.
- **Package versions stay per library** (`libs/<library>/Directory.Packages.props`), and so do package sources
  (`libs/<library>/nuget.config`). The root props pin each project's `RestoreConfigFile` to its library's config,
  because restoring through the root solution would otherwise use the root `nuget.config`.
- **Adding a project:** add it to `shinyplatform.slnx` (in the library's solution folder), to `<library>.slnf`, and,
  if CI should build or pack it, to `build.slnf`.

## Library index

| Library | Folder | Notes | Docs (`docs/src/content/docs/…`) | Skills (`libs/<library>/skills/`) | Version comes from | Ships when |
|---|---|---|---|---|---|---|
| Shiny client (BLE, GPS, push, jobs, …) | [`libs/shiny`](libs/shiny) | [CLAUDE.md](libs/shiny/CLAUDE.md) | `client/` | 31 `shiny-*` skills (core, bluetoothle, jobs, push, …) | tag | tag `shiny/vX.Y.Z` |
| Actors | [`libs/actors`](libs/actors) | [AGENTS.md](libs/actors/AGENTS.md) | `actors/` | shiny-actors | tag | tag `actors/vX.Y.Z` |
| AppDeviceBridge | [`libs/appdevicebridge`](libs/appdevicebridge) | [CLAUDE.md](libs/appdevicebridge/CLAUDE.md) | `appdevicebridge/` | shiny-appdevicebridge | tag | tag `appdevicebridge/vX.Y.Z` |
| Aspire | [`libs/aspire`](libs/aspire) | — | `aspire/` | shiny-aspire-orleans | nbgv `version.json` | push to main |
| ASP.NET | [`libs/aspnet`](libs/aspnet) | [AGENTS.md](libs/aspnet/AGENTS.md) | `aspnet/` | shiny-aspnet, shiny-web-hosting | nbgv `version.json` | push to main |
| Controls (MAUI + Blazor) | [`libs/controls`](libs/controls) | [CLAUDE.md](libs/controls/CLAUDE.md) | `controls/` | shiny-controls (in `SKILLS/`) | tag | tag `controls/vX.Y.Z` |
| DevFlow plugins | [`libs/devflow`](libs/devflow) | [README.md](libs/devflow/README.md) | — | — | `Directory.Build.props` | no CI yet |
| DocumentDb | [`libs/documentdb`](libs/documentdb) | [CLAUDE.md](libs/documentdb/CLAUDE.md) | `documentdb/` | shiny-documentdb | tag | tag `documentdb/vX.Y.Z` |
| EF Core extensions | [`libs/efcore`](libs/efcore) | [CLAUDE.md](libs/efcore/CLAUDE.md) | `efcore/` | shiny-efcore | nbgv `version.json` | push to main |
| Extensions (DI, reflector, serialization, stores) | [`libs/extensions`](libs/extensions) | [CLAUDE.md](libs/extensions/CLAUDE.md) | `di/`, `reflector/`, `serialization/`, `stores/` | shiny-di, shiny-reflector, shiny-serialization, shiny-stores | nbgv `version.json` | push to main |
| Firebase | [`libs/firebase`](libs/firebase) | [CLAUDE.md](libs/firebase/CLAUDE.md) | `client/` (push), `documentdb/` (Firestore) | shiny-firebase, shiny-firestore-mobile | tag (two lines) | tag `firebase/vX.Y.Z` or `firebase/firestore-vX.Y.Z` |
| Health | [`libs/health`](libs/health) | [CLAUDE.md](libs/health/CLAUDE.md) | `health/` | shiny-health | nbgv `version.json` | push to main |
| HTTP server | [`libs/httpserver`](libs/httpserver) | [CLAUDE.md](libs/httpserver/CLAUDE.md) | `httpserver/` | shiny-httpserver | tag | tag `httpserver/vX.Y.Z` |
| Hubs (BLE + Universal) | [`libs/hubs`](libs/hubs) | [AGENTS.md](libs/hubs/AGENTS.md) | `universalhubs/` | shiny-ble-hubs, shiny-universal-hubs | tag | tag `hubs/vX.Y.Z` |
| Localization generator | [`libs/localizegen`](libs/localizegen) | — | `localizegen/` | localizegen | nbgv `version.json` | push to main |
| MAUI platforms (tvOS, web) | [`libs/mauiplatforms`](libs/mauiplatforms) | [readme.md](libs/mauiplatforms/readme.md) | `mauiplatforms/` | — | `NextVersion` in props / tag | preview on push to main, release on tag `mauiplatforms/vX.Y.Z` |
| MAUI Shell | [`libs/mauishell`](libs/mauishell) | [CLAUDE.md](libs/mauishell/CLAUDE.md) | `mauishell/` | shiny-maui-shell | tag | tag `mauishell/vX.Y.Z` |
| Mediator | [`libs/mediator`](libs/mediator) | [CLAUDE.md](libs/mediator/CLAUDE.md) | `mediator/` | shiny-mediator | tag | tag `mediator/vX.Y.Z` |
| MSBuild permissions | [`libs/msbuildpermissions`](libs/msbuildpermissions) | — | `permissions/` | shiny-permissions-msbuild | nbgv `version.json` | push to main |
| Music | [`libs/music`](libs/music) | [CLAUDE.md](libs/music/CLAUDE.md) | `music/` | shiny-music | nbgv `version.json` | push to main |
| OBD | [`libs/obd`](libs/obd) | [CLAUDE.md](libs/obd/CLAUDE.md) | `obd/` | shiny-obd | tag | tag `obd/vX.Y.Z` |
| Push extensions (server) | [`libs/pushextensions`](libs/pushextensions) | [CLAUDE.md](libs/pushextensions/CLAUDE.md) | `extensions-push/` | shiny-extensions-push | nbgv `version.json` | push to main |
| Recognition intelligence | [`libs/recogintelligence`](libs/recogintelligence) | [CLAUDE.md](libs/recogintelligence/CLAUDE.md) | `faceintelligence/`, `voiceintelligence/`, `documentintelligence/` | — | nbgv `version.json` | push to main |
| Speech, AI conversation, audio | [`libs/speech`](libs/speech) | [CLAUDE.md](libs/speech/CLAUDE.md) | `speech/`, `aiconversation/`, `audio/` | shiny-speech, shiny-aiconversation | nbgv `version.json` | push to main |

"tag" means the version is the git tag: `Directory.Build.props` defaults to `0.0.0-dev` and the release workflow
stamps `-p:Version` from the tag, so **there is no version to bump in the repo**. See
[.agents/ci-and-releases.md](.agents/ci-and-releases.md) for how each kind releases.

## Every fix or feature

A change isn't done until all of these match, in the same change (the library's notes say exactly where each one
lives and add library-specific steps):

1. **Code + tests.** Run the library's test suite before calling it done. Generator snapshot tests (Verify): review
   `*.received.txt`, then promote to `*.verified.txt`.
2. **Docs page** under `docs/src/content/docs/<section>/`. Run `npm run build` in `docs/` after MDX changes, because
   MDX errors only show up at build time.
3. **Release note** in that section's `release-notes.mdx`, as a single `<RN type="feature|enhancement|fix|breaking">`
   line (`import RN from '/src/components/ReleaseNote.astro'`). Which version heading it goes under (a `TBD` section,
   the next tag, the `version.json` version) is library-specific, so follow the library's notes. An `<RN>` holding a
   code fence needs its tags on their own lines.
4. **Skill** in `libs/<library>/skills/<skill>/SKILL.md` (+ `reference/`). It's the agent-facing "how to generate
   correct code" doc: keep it aligned with the API, and update its trigger keywords when public API is added. Edit
   the library's copy, **never** `skills/plugins/shiny/skills/` directly (that copy is synced from the library, see
   below).
5. **`libs/<library>/readme.md`**, which is packed into the NuGet package (`PackageReadmeFile`).

A change that crosses libraries (say, an httpserver change that hubs then uses) is still a change per library: each
part follows the list above, and the libraries keep consuming each other **as published NuGet packages**
(`PackageReference` with versions pinned in that library's `Directory.Packages.props`). So the dependency ships
first and the consumer bumps its pin afterwards. Don't switch libraries to `ProjectReference`s on your own: that
changes how every package is versioned and is a repo-wide decision.

## Conventions that hold everywhere

- **No leftover cruft.** When a member, type or package is removed or replaced, delete it outright: no `[Obsolete]`
  shims, forwarding stubs, dead flags or "kept for back-compat" wrappers. A clean breaking change with a
  `breaking` release note is preferred. Update every call site, test, sample and doc in the same change.
- **Blog posts only when explicitly asked**, never as part of a fix or feature. When asked, follow
  [.agents/blog-posts.md](.agents/blog-posts.md).
- **Blazor samples embedded in the docs** (controls, shiny, speech, mediator) publish to
  `https://www.shinylib.net/samples/<library>/`. Their routes are a public contract: renaming a route means
  updating the docs page that embeds it in the same change. The embed protocol (`?embed=1`, `wwwroot/js/embed.js`,
  `docs/src/components/BlazorSample.astro`) is shared, so change it everywhere at once. Details:
  [docs/CLAUDE.md](docs/CLAUDE.md) and the library's notes.
- **Docs-only facts come from the source.** When writing docs, verify the API against `libs/` rather than inventing it.
- **Generated files** in `docs/` (`dist/`, `.astro/`, `src/data/skills.json`, …) are never edited by hand. See
  [docs/CLAUDE.md](docs/CLAUDE.md).

## CI and releases (summary)

Full detail: [.agents/ci-and-releases.md](.agents/ci-and-releases.md).

- Each library's workflows are `.github/workflows/<library>-*.yml`. They run only when `libs/<library>/**` (or the
  workflow file) changes, with `working-directory: libs/<library>`.
- Tags are prefixed with the library: `httpserver/v3.3.0`. Pushing one releases **that library only**. The old
  repos' tags were imported with the same prefix.
- Skills: a library's release (or, for some libraries, any skills change) opens a PR copying
  `libs/<library>/skills/*` into `skills/plugins/shiny/skills/`. Merging it mirrors `skills/` to shinyorg/skills.
- Pages: one `gh-pages` branch. The docs are at the root and each web sample is under `samples/<library>/`. Each
  workflow replaces only its own folder.

## Reading library notes written before the monorepo

The library notes describe the library as if it were its own repo. Read them like this:

| Notes say | In the monorepo it is |
|---|---|
| "repo root", `readme.md`, `src/`, `tests/`, `.github/…` | relative to `libs/<library>/` (except `.github`, see below) |
| `.github/workflows/release.yml`, `ci.yml`, `build.yml`, `deploy-blazor-sample.yml` | `.github/workflows/<library>-release.yml`, etc., at the repo root |
| tag `vX.Y.Z` (or `firestore-vX.Y.Z`) | tag `<library>/vX.Y.Z` (`firebase/firestore-vX.Y.Z`) |
| `sync-skills.yml` opens a PR against shinyorg/skills | `_sync-skills.yml` opens a PR in this repo; `skills-mirror.yml` updates shinyorg/skills |
| the documentation repo / `docs` | the `docs/` folder at the repo root |
| `shinyorg.github.io/<sample>/` | `https://www.shinylib.net/samples/<sample>/` |
| `<Something>.slnx` / `.sln` (the library's solution) | `libs/<library>/<library>.slnf`, a filter over the root `shinyplatform.slnx` |
| a GitHub link to `shinyorg/<library>` | `shinyorg/shinyplatform` (old numbered issues and PRs stay in the archived repos) |
| a sibling repo (`libs/httpserver`, `libs/documentdb`, …) | the folder named. `~/Desktop/dev/blog` (personal blog) and `~/Desktop/dev/webapphost` are still separate repos |
| branches `v6`, `v3`, `dev`, `preview` | there is only `main`; branch per change and merge to main |

## References

- [.agents/ci-and-releases.md](.agents/ci-and-releases.md): workflows, releasing each kind of library, skills sync
  and mirror, Pages, the secrets and repo settings the workflows need, adding a new library
- [.agents/blog-posts.md](.agents/blog-posts.md): docs-site and personal-blog post rules
- [docs/CLAUDE.md](docs/CLAUDE.md): the documentation site (commands, layout, builders, embeds, generated data)
- [skills/README.md](skills/README.md): the `shiny` plugin and its skill list
- [README.md](README.md): what this repo is and the migration status
