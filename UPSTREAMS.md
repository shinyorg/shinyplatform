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
| `libs/controls` | [shinyorg/controls](https://github.com/shinyorg/controls) | `main` | `1414acac42991e282215f8489c66b8cdd4b11083` | 2026-12-30 | Fix tabs |
| `libs/documentdb` | [shinyorg/DocumentDb](https://github.com/shinyorg/DocumentDb) | `main` | `050971a8a0d1948072c266d37a6d71a7fd03f9aa` | 2026-12-24 | Deploy ShinyDocDbMyAdmin 15.3.0 to the Dockhand stack |
| `libs/efcore` | [shinyorg/efcore](https://github.com/shinyorg/efcore) | `v1` | `89c15e04ecf81fefa7b5c5c99e0b5e424bf9dcf3` | 2026-11-07 | Update readme.md |
| `libs/extensions` | [shinyorg/extensions](https://github.com/shinyorg/extensions) | `main` | `b5293e0b7c9d1537cda8db42a1f98aa78a77c42c` | 2026-12-27 | Fix bugs from code review: binary codecs, release workflow, JSON context ownership |
| `libs/firebase` | [shinyorg/firebase](https://github.com/shinyorg/firebase) | `main` | `e21cbbe91030549c02a6cfd05496fc75dda7e469` | 2026-12-02 | Remove the Firestore emulator samples |
| `libs/health` | [shinyorg/Health](https://github.com/shinyorg/Health) | `main` | `134a0245c9c206605ea8fcb68487dedce64dde61` | 2026-12-21 | Bump version to 3.0.0 |
| `libs/httpserver` | [shinyorg/httpserver](https://github.com/shinyorg/httpserver) | `main` | `a256a8fa464fc98e261e9b32f48dfbea46425589` | 2026-12-22 | 4.0: metrics for rate limiting, tunnels, gRPC and MCP; remove Switchboard |
| `libs/hubs` | [shinyorg/hubs](https://github.com/shinyorg/hubs) | `main` | `d50c765391fbf1e836786686721916772c1f3fdb` | 2026-12-30 | Create browser-viewers.md |
| `libs/localizegen` | [shinyorg/localizegen](https://github.com/shinyorg/localizegen) | `main` | `e4e0ba4e548f5709091f76b14687f86443e04792` | 2026-11-13 | Update README.md |
| `libs/mauiplatforms` | [shinyorg/mauiplatforms](https://github.com/shinyorg/mauiplatforms) | `main` | `5a66fe9cbeaf7d2829ff0d1ac38d04e7173d3e5a` | 2026-12-30 | Bump next versions after skia 0.4.0, impeller 0.3.15, mg 0.2.12, web 0.9.7, tvOS 0.9.6, drawn 0.1.0-beta.3 and themes 0.1.3 releases |
| `libs/mauishell` | [shinyorg/mauishell](https://github.com/shinyorg/mauishell) | `main` | `2eaeaea177fc977c3c5eef3973130d3aa6fb8559` | 2026-12-27 | IPageInitialize, NavigateForResult, notification taps, privacy screen, telemetry, navigation analyzers |
| `libs/mediator` | [shinyorg/mediator](https://github.com/shinyorg/mediator) | `main` | `f5052c2f33e8c7637cd66b6ea7edc97ee415f3ab` | 2026-12-30 | Telemetry middleware, mediator spans last the whole call, primitive JSON resolver; Blazor sample refresh |
| `libs/msbuildpermissions` | [shinyorg/msbuildpermissions](https://github.com/shinyorg/msbuildpermissions) | `main` | `e8e25d2b54aabb7c0e3405abaa74c730c9c476c5` | 2026-03-25 | Update Shiny.Permissions.MSBuild.slnx |
| `libs/music` | [shinyorg/music](https://github.com/shinyorg/music) | `v4` | `49f1386b4a8f7521dc8689c764c45aec11bed6e6` | 2026-10-26 | Update README.md |
| `libs/obd` | [shinyorg/obd](https://github.com/shinyorg/obd) | `main` | `c47fd117ca6f7d53df9d3272e9c006b5aff2b803` | 2026-11-24 | Updates |
| `libs/pushextensions` | [shinyorg/pushextensions](https://github.com/shinyorg/pushextensions) | `main` | `eb1a0db2b3415704a19e0bc2f5e39a867d5590ff` | 2026-12-23 | APNs broadcast channels, location queries and Shiny.Extensions.Push.AspNetCore |
| `libs/recogintelligence` | [shinyorg/recogintelligence](https://github.com/shinyorg/recogintelligence) | `main` | `8ce66845d40ae312027b7a3dae57eecc797116a2` | 2026-12-04 | Target .NET 11 and update to the latest packages |
| `libs/shiny` | [shinyorg/shiny](https://github.com/shinyorg/shiny) | `main` | `50bf4d6b72e1f81a907f7665cbff72c47667ca33` | 2026-12-30 | Add a Windows/Linux notification smoke test |
| `libs/speech` | [shinyorg/speech](https://github.com/shinyorg/speech) | `main` | `1b8dda158bcd695024f43924543bbdda295fb21f` | 2026-12-30 | Linux capture and monitoring stop without crashing (v4.1.1) |
| `docs` | [shinyorg/documentation](https://github.com/shinyorg/documentation) | `main` | `edb45933242f7244893aad409197d6710877d04d` | 2026-12-30 | Update release-notes.mdx |
| `skills` | [shinyorg/skills](https://github.com/shinyorg/skills) | `main` | `c3e23930c18d345c8b6c562b3a5d976320f3b95e` | 2026-12-30 | Merge pull request #591 from shinyorg/update-skills-mediator |

Notes:

- **efcore and music** track their repo's default branch, which is a version branch (`v1`, `v4`), not `main`.
  **extensions** tracked `v6` (its default branch) through `97dfde5b`; its v7 work (split serializers, CBOR /
  MessagePack / BSON) landed on `main`, which it is synced from since.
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

## Pending upstream (checked 2026-12-30, after the extensions v7, shiny 7.5.0, mauiplatforms skia 0.4.0 / web 0.9.7, controls 3.2.3, mediator 7.1.0 and mauishell syncs)

Every folder is synced through its row above. Left out on purpose or adapted:

- **The self-hosted Mac runner**, now in two repos. shiny moved CI pushes, manual runs and releases there
  (`runs-on: ${{ github.event_name == 'pull_request' && 'xcode-27' || 'self-hosted' }}`, `DOTNET_INSTALL_DIR` in the
  runner's tool cache, `Select Xcode` only on hosted images), then same-repo pull requests and the Blazor sample deploy
  too (`4fd27747`, fork PRs stay hosted through a `head.repo.full_name != github.repository` guard; `0c08b400` installs
  GNU tar there for upload-pages-artifact), with matching notes in its CLAUDE.md. mauiplatforms moved every macOS job
  the same way (`7e69c2b`). Those runners are registered to shinyorg/shiny and shinyorg/mauiplatforms; this repo would
  need its own (repo or org runner) first. Needs a decision. The runner-independent parts came in: the release
  regenerates the Live Activities Xcode project like CI, `command -v xcodegen ||`, the Blazor sample deploys on the
  libraries' browser code, and mauiplatforms' new Skia core, Impeller core, templates and Impeller Windows test steps.
- **shiny**'s `tests/Shiny.Notifications.Smoke` isn't in upstream's solution; here it's in `shinyplatform.slnx` and
  `shiny.slnf` (not `shiny.build.slnf`). Its `run-vm.sh` copies the monorepo's top-level files and `libs/shiny` to the
  VM instead of upstream's whole repo.
- **mauiplatforms**' `MAUI Platforms.slnx` doesn't list the new Linux and Windows Impeller package smoke apps; they're
  in `shinyplatform.slnx` and `mauiplatforms.slnf` with `Build Project="false"`, like the other smoke apps. Upstream's
  new `AGENTS.md` is `.agents/libraries/mauiplatforms.md`.
- **extensions**' Binary.Tests pin `MessagePack` 4.1.2 and `MongoDB.Bson` 3.14.2 upstream; here they use the root's
  4.1.1 (what hubs and shiny ship with) and 3.14.1 (matching `MongoDB.Driver`). They're only interop checks. The
  library's root-default resets for symbol packages are gone, as upstream now ships `.snupkg`s.
- **Unmerged upstream branches**, not synced: controls' and documentation's `theming-v2`, and mauiplatforms'
  `fix/web-map-batch-pin-updates`.
- **mauiplatforms**' `MAUI Platforms.slnx` also lists the benchmark heads, MauiWebRunner, the Impeller package smoke apps
  and the web template content projects; they're in `shinyplatform.slnx` and `mauiplatforms.slnf` here (smoke and
  template projects with `Build Project="false"`, as upstream).
- **docs**: `client/airplay/index.mdx` was rewritten in the monorepo (Dec 3), so upstream's two AirPlay bug-fix edits
  (owner-only credential file, `Replace` closes the previous sender's connection) were ported into it by hand. The
  pre-existing `shinyorg/skills` links in `AgentPrompt.astro` / `agentPrompt.ts` and the `shinyorg/documentation` link
  on `foundation/support.mdx` are unchanged. Links to old upstream PRs (`shinyorg/controls/pull/88`) stay as they are.
- **aspire**'s transitive security pins (`Microsoft.Bcl.Cryptography` 11.0.1, `YamlDotNet` 18.1.2, through
  `CentralPackageTransitivePinningEnabled`): turning transitive pinning on for aspire against the shared root props
  downgrades ~37 of its dependencies (the Microsoft.Extensions 11.0.1 line, Roslyn analyzers pinned low on purpose), so
  aspire still restores with NU1903 warnings for those two. Needs a decision: a library-scoped pin, or moving those
  root pins forward.
- **health** and **appdevicebridge** moved to Microsoft.Maui.Controls 11.0.20 upstream; the root keeps MAUI at 11.0.10
  (every library's `MauiVersion`), and both build on it.
- **hubs**' `v4` CI branch triggers and AGENTS.md's "3.3.0 is skipped / v4" note are upstream-only.
- shinyorg/documentation's `AGENTS.md`, its generated `src/data/skills.json` (regenerated here from `skills/`), and
  extensions' `version.json` bump.
- **Release tags made upstream since the import aren't in this repo** (for example `controls/v3.1.12`, `hubs/v4.0.1`,
  `speech/v4.1.0`, `shiny/v7.3.2`, `httpserver/v4.0.0`, `hubs/v4.1.0`, `appdevicebridge/v4.2.1`, and since the last
  check `controls/v3.2.1`-`v3.2.3`, `shiny/v7.4.0` and `v7.5.0`, `mediator/v7.1.0`, `hubs/v4.1.3`, `speech/v4.1.1` and
  mauiplatforms' `v0.9.6-beta`, `v0.9.7-beta`, `skia-v0.3.13`-`v0.4.0-beta`, `impeller-v0.3.13`-`v0.3.15-beta`,
  `mg-v0.2.10`-`v0.2.12-beta`, `tvos-v0.9.6-beta`, `drawn-v0.1.0-beta.3` and `themes-v0.1.3-beta`).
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
