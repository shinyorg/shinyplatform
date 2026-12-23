# Upstream repos

Every folder in this monorepo was brought in from its own GitHub repo. Until those repos are archived, work can still
land in them, and this file records **the last upstream commit each folder has been synced to**, so new upstream work
can be pulled in without guessing.

**Keep it current:** whenever you bring upstream changes into the monorepo, update that row's commit, date and subject
in the same change. The commit is the last upstream commit whose changes are in the monorepo, whether they came in by
merge, by patch or by hand.

## Synced through

| Folder | Upstream repo | Branch | Synced through | Date | Upstream subject |
|---|---|---|---|---|---|
| `libs/actors` | [shinyorg/actors](https://github.com/shinyorg/actors) | `main` | `53e6cf8d4ea24f6765a1e8a837f1b285b255cf10` | 2026-12-11 | Remove DocumentDb reminders through a typed query so strict stores don't need the actor type info |
| `libs/appdevicebridge` | [shinyorg/appdevicebridge](https://github.com/shinyorg/appdevicebridge) | `main` | `21c63f7156c4759267d40759fcaff890c9c40382` | 2026-12-22 | Move to Universal Hubs 4.0.0 and update every package |
| `libs/aspire` | [shinyorg/aspire](https://github.com/shinyorg/aspire) | `main` | `ecd93fbb6c1bc5db861bde559876e8cce75eacd3` | 2026-12-22 | net11.0, Aspire 17 and latest packages; tag-driven releases |
| `libs/aspnet` | [shinyorg/aspnet](https://github.com/shinyorg/aspnet) | `main` | `330efca5f6d9e82256ce5426542faeb144e0423f` | 2026-10-25 | Ask issue filers to star the repository |
| `libs/controls` | [shinyorg/controls](https://github.com/shinyorg/controls) | `main` | `eeffab753304f7d785a697a5cf2084af6b01aefe` | 2026-12-22 | Audio filters on MediaElement and CameraView, and a MediaElement speed button |
| `libs/documentdb` | [shinyorg/DocumentDb](https://github.com/shinyorg/DocumentDb) | `main` | `0293a8d1c5a983f8643db94c98c74dd143814f12` | 2026-12-17 | Deploy ShinyDocDbMyAdmin 15.2.0 to the Dockhand stack |
| `libs/efcore` | [shinyorg/efcore](https://github.com/shinyorg/efcore) | `v1` | `89c15e04ecf81fefa7b5c5c99e0b5e424bf9dcf3` | 2026-11-07 | Update readme.md |
| `libs/extensions` | [shinyorg/extensions](https://github.com/shinyorg/extensions) | `v6` | `97dfde5ba04bf95d0e0babea9887edea1ada211a` | 2026-12-10 | Honor a registered JsonSerializerContext's own options |
| `libs/firebase` | [shinyorg/firebase](https://github.com/shinyorg/firebase) | `main` | `e21cbbe91030549c02a6cfd05496fc75dda7e469` | 2026-12-02 | Remove the Firestore emulator samples |
| `libs/health` | [shinyorg/Health](https://github.com/shinyorg/Health) | `main` | `134a0245c9c206605ea8fcb68487dedce64dde61` | 2026-12-21 | Bump version to 3.0.0 |
| `libs/httpserver` | [shinyorg/httpserver](https://github.com/shinyorg/httpserver) | `main` | `a256a8fa464fc98e261e9b32f48dfbea46425589` | 2026-12-22 | 4.0: metrics for rate limiting, tunnels, gRPC and MCP; remove Switchboard |
| `libs/hubs` | [shinyorg/hubs](https://github.com/shinyorg/hubs) | `main` | `bedff2ec5539cc834f92e44daf63e8f3c31dc790` | 2026-12-22 | Telemetry, ASP.NET Core and WebSockets over HTTP/2 (traces on every transport, metrics on the app's IMeterFactory, Shiny.UniversalHubs.AspNetCore); move to Shiny.Net.HttpServer 4.0 |
| `libs/localizegen` | [shinyorg/localizegen](https://github.com/shinyorg/localizegen) | `main` | `e4e0ba4e548f5709091f76b14687f86443e04792` | 2026-11-13 | Update README.md |
| `libs/mauiplatforms` | [shinyorg/mauiplatforms](https://github.com/shinyorg/mauiplatforms) | `main` | `1e9cce4435c9d4bf5311bcbc4e3c56673eb57797` | 2026-12-22 | Bump next versions after v0.9.5, tvos-v0.9.5, skia/impeller 0.3.11 and mg 0.2.8 releases; release table and version notes in the skills |
| `libs/mauishell` | [shinyorg/mauishell](https://github.com/shinyorg/mauishell) | `main` | `e285580fac9ce9c8dbd11cd0d1a3a817c79f62cf` | 2026-11-24 | Generator: trim-safe AI tools, nullable optional reference parameters; docs: AI extensions are opt-in |
| `libs/mediator` | [shinyorg/mediator](https://github.com/shinyorg/mediator) | `main` | `5469dd35b13da727afd6dbba1e6a5c5ae12e2afe` | 2026-12-10 | HTTP contracts: records, value formatting, diagnostics; OpenAPI enums/decimal/byte[]; Blazor JS initializer |
| `libs/msbuildpermissions` | [shinyorg/msbuildpermissions](https://github.com/shinyorg/msbuildpermissions) | `main` | `e8e25d2b54aabb7c0e3405abaa74c730c9c476c5` | 2026-03-25 | Update Shiny.Permissions.MSBuild.slnx |
| `libs/music` | [shinyorg/music](https://github.com/shinyorg/music) | `v4` | `49f1386b4a8f7521dc8689c764c45aec11bed6e6` | 2026-10-26 | Update README.md |
| `libs/obd` | [shinyorg/obd](https://github.com/shinyorg/obd) | `main` | `c47fd117ca6f7d53df9d3272e9c006b5aff2b803` | 2026-11-24 | Updates |
| `libs/pushextensions` | [shinyorg/pushextensions](https://github.com/shinyorg/pushextensions) | `main` | `c325f46adcbde8df2aede62e96d026b71a1d242d` | 2026-10-26 | Add cross-platform notification images |
| `libs/recogintelligence` | [shinyorg/recogintelligence](https://github.com/shinyorg/recogintelligence) | `main` | `8ce66845d40ae312027b7a3dae57eecc797116a2` | 2026-12-04 | Target .NET 11 and update to the latest packages |
| `libs/shiny` | [shinyorg/shiny](https://github.com/shinyorg/shiny) | `main` | `6adb26a50a9b36431601ba5e8b9e83a2ef6106ff` | 2026-12-14 | Discovery: managed mDNS publishing no longer mistakes its own probe for a rival |
| `libs/speech` | [shinyorg/speech](https://github.com/shinyorg/speech) | `main` | `5fef985060cd16b8aa6eca1a09cbbf02447461d1` | 2026-12-16 | Choose microphones and speakers: ordered lists, the first one connected used, else the system default |
| `docs` | [shinyorg/documentation](https://github.com/shinyorg/documentation) | `main` | `8b16938a92f33dec3de65680ae01e4d037ce27c7` | 2026-12-22 | Update astro.config.mjs |
| `skills` | [shinyorg/skills](https://github.com/shinyorg/skills) | `main` | `4c1e5fd28b871d4c973867b8fa5c11928500f976` | 2026-12-22 | Merge pull request #574 from shinyorg/update-skills-appdevicebridge-v4.2.1 |

Notes:

- **efcore, extensions and music** track their repo's default branch, which is a version branch (`v1`, `v6`, `v4`),
  not `main`.
- **mediator** was imported from `v6.0` and later synced from `main`; `v6.0` holds nothing that `main` doesn't.
  **speech** was imported from `v3` and later synced from `main` (where it now releases from); `v3` is contained in `main`.
- **shiny**'s `v6` branch is the old maintenance line and isn't tracked here.
- **skills**: the monorepo's `skills/` is now the only copy (merging to `main` publishes the plugin). shinyorg/skills
  still receives automated `Update skills from shinyorg/<library>` PRs from the old library repos, so those can carry
  skill changes that came with an upstream library commit. Prefer syncing the skill from the library repo's commit
  itself, and only use this row to spot what was missed.
- **devflow** (shinyorg/devflow) was imported at `d4274111276d065947ef9a3cc586cf90141418a4` and removed again in the
  consolidation (`e07fd455a`). It isn't part of the monorepo and isn't tracked.
- Some upstream commits were already applied by hand during the monorepo consolidation (the Dec 2 removals in
  controls, firebase, mauiplatforms and mediator); the rows above already count them as synced.
- A synced commit can arrive adapted rather than verbatim (renamed files, root package pins, monorepo paths in
  docs and skills); "Pending upstream" lists anything deliberately left out.
- **mauiplatforms**' Skia backend (synced 2026-12-07) came from a branch merged with many parallel merges, so some
  intermediate commits here took upstream's file contents where patches overlapped; the final tree matches upstream
  `d8ab7f43` except for the monorepo adaptations (props, solutions, workflow, readme links, `mauiplatforms/skia-v` tags).
  The next 37 commits (`d8ab7f43..51c68d24`) came in as one snapshot commit of upstream `main`, and so did the 60
  after them (`51c68d24..4f1f71a7`: the Microsoft.Maui.Graphics and Impeller backends, the MAUI Web Runner, the Web
  Samples workflow), and so did the 144 after them (`4f1f71a7..0ef9b7f0`: one shared gallery for every backend, one
  browser Essentials package replacing the per-backend web Essentials, Impeller on Windows and Linux, Impeller maps,
  the tvOS Shiny controls and Top Shelf). Upstream's `mg-v*` and `impeller-v*` tags are `mauiplatforms/mg-v*` and `mauiplatforms/impeller-v*`
  here, its `graphics.slnf` / `impeller-release.slnf` / `impeller.slnf` are `mauiplatforms.graphics.build.slnf` /
  `mauiplatforms.impeller.build.slnf` / `mauiplatforms.impeller.slnf`, and `web-samples.yml` is
  `mauiplatforms-web-samples.yml` (publishing to `samples/mauiplatforms` through `_pages-publish.yml`).
- **mauiplatforms**' next 98 commits (`b24639a9..1e9cce44`, 15 of them merges) also came in as one snapshot commit: tvOS,
  the drawn controls layer, the themes and the Shiny control packages each became a release line of their own
  (`mauiplatforms/tvos-v`, `drawn-v`, `themes-v` and `controls-v` tags, `mauiplatforms.tvos.build.slnf`,
  `mauiplatforms.drawn.build.slnf`, `mauiplatforms.themes.build.slnf` and `mauiplatforms.controls.build.slnf` here, their
  jobs in `mauiplatforms-build.yml`), and upstream's own skills (`skills/shiny-maui-*`) now publish to the shiny plugin.
  Upstream's root `Directory.Build.props` pack items are `Version` / `ShinyPackageReadme` groups here.
- **docs** were synced through `c9291904` with upstream's blobs fetched in, so `git am -3` merged them; the conflicts were
  the monorepo's links, which stay (`shinyorg/mauiplatforms` → `shinyorg/shinyplatform/tree/main/libs/mauiplatforms`,
  `shinyorg.github.io/mauiplatforms` → `www.shinylib.net/samples/mauiplatforms`, the same for hubs).

## Pending upstream (checked 2026-12-22, again after the httpserver 4.0, hubs 4.1 and appdevicebridge 4.2.1 releases)

Every folder is synced through its row above. Left out on purpose or adapted:

- **aspire**'s transitive security pins (`Microsoft.Bcl.Cryptography` 11.0.1, `YamlDotNet` 18.1.2, through
  `CentralPackageTransitivePinningEnabled`): turning transitive pinning on for aspire against the shared root props
  downgrades ~37 of its dependencies (the Microsoft.Extensions 11.0.1 line, Roslyn analyzers pinned low on purpose), so
  aspire still restores with NU1903 warnings for those two. Needs a decision: a library-scoped pin, or moving those
  root pins forward.
- **health** and **appdevicebridge** moved to Microsoft.Maui.Controls 11.0.20 upstream; the root keeps MAUI at 11.0.10
  (every library's `MauiVersion`), and both build on it. The Shiny packages they moved to (controls 3.1.12,
  Shiny.Audio / Speech / AiConversation 4.1.0, Health 3.0.0, DocumentDb 15.2.0, Universal Hubs 4.1.0, HttpServer 4.0.0)
  are the root pins now, so the hubs and recogintelligence exceptions are gone.
- **hubs**' `v4` CI branch triggers and AGENTS.md's "3.3.0 is skipped / v4" note are upstream-only.
- shinyorg/documentation's `AGENTS.md`, its generated `src/data/skills.json` (regenerated here from `skills/`), and
  extensions' `version.json` bump.
- **Release tags made upstream since the import aren't in this repo** (for example `controls/v3.1.12`, `hubs/v4.0.1`,
  `mauiplatforms/skia-v0.3.11-beta`, `mauiplatforms/drawn-v0.1.0-beta.2`, `speech/v4.1.0`, `shiny/v7.3.2`, `httpserver/v4.0.0`, `hubs/v4.1.0`, `appdevicebridge/v4.2.1`).
  mauiplatforms' `drawn-release`, `themes-release` and `controls-release` jobs read the newest `mauiplatforms/<line>-v`
  tags, so import those before releasing a drawn, themes or controls line from here.

When you check again and find newer upstream commits, list here what's left and why.

## Syncing a library

From the upstream clone (they sit beside this repo in `~/Desktop/dev/shinyorg/<repo>`, documentation in
`~/Desktop/dev/documentation`):

```bash
cd ../<repo> && git fetch origin
git log --oneline <synced-through>..origin/<branch>        # what's new
```

Apply it to the monorepo with the paths moved under the library's folder, from the monorepo root:

```bash
L=libs/<library>
git -C ../<repo> format-patch --stdout <synced-through>..origin/<branch> \
  | git am -3 --directory=$L \
      --exclude="$L/.github/*" --exclude="$L/global.json" --exclude="$L/version.json" --exclude="$L/skills/*"
```

`--exclude` matches the path *after* `--directory` prefixes it, so the patterns carry the `libs/<library>/` prefix.
For the docs use `L=docs`. Then handle by hand what the excludes dropped, because those paths moved:

- `skills/<skill>/` upstream → `skills/plugins/shiny/skills/<skill>/` here.
- `.github/workflows/*.yml` upstream → `.github/workflows/<library>-*.yml` at the repo root, only if the change still
  applies (Nerdbank versioning, `global.json` and per-repo publishing rules are gone, see [AGENTS.md](AGENTS.md)).
- `Directory.Packages.props` changes go into the root `Directory.Packages.props`.

**Don't `git am --abort` partway through a series:** it rewinds to before the *first* patch, dropping the ones that
already applied. Resolve the failing patch (or apply it with `git apply` and commit by hand), then `git am --continue`.
`error: sha1 information is lacking` means a file in that patch was rewritten in the monorepo (renamed, retargeted,
paths changed): exclude it, apply the rest, and port that file's hunks by hand.

If `git am` conflicts on files the consolidation rewrote (props, solutions, readmes), apply the rest and port those
hunks by hand. Build and test the library, then update its row above to the last upstream commit you brought in.
