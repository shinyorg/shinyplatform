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
| `libs/actors` | [shinyorg/actors](https://github.com/shinyorg/actors) | `main` | `9521c8bcf364f45755450651a3c0309dc46d08aa` | 2026-11-30 | Fix startup reminder catch-up re-scheduling reminders registered meanwhile |
| `libs/appdevicebridge` | [shinyorg/appdevicebridge](https://github.com/shinyorg/appdevicebridge) | `main` | `9ab5faaa4ca24ebae247643d48d46db7850b33dd` | 2026-11-27 | Move the hubs bridge to Universal Hubs 3.0.0 |
| `libs/aspire` | [shinyorg/aspire](https://github.com/shinyorg/aspire) | `main` | `11e13adf68bc2579deba0d69d9cbad1d34c8eb29` | 2026-10-21 | Add NuGet Copyright metadata |
| `libs/aspnet` | [shinyorg/aspnet](https://github.com/shinyorg/aspnet) | `main` | `330efca5f6d9e82256ce5426542faeb144e0423f` | 2026-10-25 | Ask issue filers to star the repository |
| `libs/controls` | [shinyorg/controls](https://github.com/shinyorg/controls) | `main` | `8549e58e35710c1289499f94947971e2fcad7908` | 2026-12-02 | Remove the spikes projects |
| `libs/documentdb` | [shinyorg/DocumentDb](https://github.com/shinyorg/DocumentDb) | `main` | `eec1d8be716c65b8341359c4573bc2da1f6805b0` | 2026-11-27 | Merge branch 'main' of https://github.com/shinyorg/DocumentDb |
| `libs/efcore` | [shinyorg/efcore](https://github.com/shinyorg/efcore) | `v1` | `89c15e04ecf81fefa7b5c5c99e0b5e424bf9dcf3` | 2026-11-07 | Update readme.md |
| `libs/extensions` | [shinyorg/extensions](https://github.com/shinyorg/extensions) | `v6` | `eb8cc3642656d05cf9f8e85331035ad350078537` | 2026-11-17 | Fix nullable primitive JSON serialization |
| `libs/firebase` | [shinyorg/firebase](https://github.com/shinyorg/firebase) | `main` | `e21cbbe91030549c02a6cfd05496fc75dda7e469` | 2026-12-02 | Remove the Firestore emulator samples |
| `libs/health` | [shinyorg/Health](https://github.com/shinyorg/Health) | `main` | `7006d344887f64e8fe828ca0751a7062c04a4b3f` | 2026-11-29 | Updates |
| `libs/httpserver` | [shinyorg/httpserver](https://github.com/shinyorg/httpserver) | `main` | `dc6c5a9bb03e78189fb9dba0f171fc3542590cb6` | 2026-11-27 | Take delivered bytes off a stream's outstanding count before resizing its window |
| `libs/hubs` | [shinyorg/hubs](https://github.com/shinyorg/hubs) | `main` | `3b1d827793696da62edc44228bd6a3e61679f2a7` | 2026-11-30 | Client calls start after the pushes sent before them |
| `libs/localizegen` | [shinyorg/localizegen](https://github.com/shinyorg/localizegen) | `main` | `e4e0ba4e548f5709091f76b14687f86443e04792` | 2026-11-13 | Update README.md |
| `libs/mauiplatforms` | [shinyorg/mauiplatforms](https://github.com/shinyorg/mauiplatforms) | `main` | `2be3c2cd2fd71bc3dc2d1d83a5407fb8afac1786` | 2026-12-02 | CI: only version tags publish to nuget.org |
| `libs/mauishell` | [shinyorg/mauishell](https://github.com/shinyorg/mauishell) | `main` | `e285580fac9ce9c8dbd11cd0d1a3a817c79f62cf` | 2026-11-24 | Generator: trim-safe AI tools, nullable optional reference parameters; docs: AI extensions are opt-in |
| `libs/mediator` | [shinyorg/mediator](https://github.com/shinyorg/mediator) | `main` | `de59f7142245ed595d7e3975988bee8c022fdc04` | 2026-12-02 | Remove Shiny.Mediator.HttpTransferBroadcast |
| `libs/msbuildpermissions` | [shinyorg/msbuildpermissions](https://github.com/shinyorg/msbuildpermissions) | `main` | `e8e25d2b54aabb7c0e3405abaa74c730c9c476c5` | 2026-03-25 | Update Shiny.Permissions.MSBuild.slnx |
| `libs/music` | [shinyorg/music](https://github.com/shinyorg/music) | `v4` | `49f1386b4a8f7521dc8689c764c45aec11bed6e6` | 2026-10-26 | Update README.md |
| `libs/obd` | [shinyorg/obd](https://github.com/shinyorg/obd) | `main` | `c47fd117ca6f7d53df9d3272e9c006b5aff2b803` | 2026-11-24 | Updates |
| `libs/pushextensions` | [shinyorg/pushextensions](https://github.com/shinyorg/pushextensions) | `main` | `c325f46adcbde8df2aede62e96d026b71a1d242d` | 2026-10-26 | Add cross-platform notification images |
| `libs/recogintelligence` | [shinyorg/recogintelligence](https://github.com/shinyorg/recogintelligence) | `main` | `d6ac3a3e71888641f4c42a39705be5a6ea6c0103` | 2026-11-06 | Harden face camera sessions and enrollment |
| `libs/shiny` | [shinyorg/shiny](https://github.com/shinyorg/shiny) | `main` | `016d6cb039c23097f09ba42c2c2cb621ce5904bd` | 2026-12-03 | Add Shiny.AirPlay - AirPlay audio sending and receiving |
| `libs/speech` | [shinyorg/speech](https://github.com/shinyorg/speech) | `main` | `9c3b3dc5d0f43e2de3be8962670f165967797f44` | 2026-12-03 | Whisper: give each app only its own platform's natives |
| `docs` | [shinyorg/documentation](https://github.com/shinyorg/documentation) | `main` | `0221515f1f818ce3118e678150c31c680730f324` | 2026-12-03 | Updates |
| `skills` | [shinyorg/skills](https://github.com/shinyorg/skills) | `main` | `045a54f7e4de1f5aa8687c8206b1e0e124392651` | 2026-12-03 | Merge pull request #528 from shinyorg/update-skills-controls-main |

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

## Pending upstream (checked 2026-12-04)

Upstream commits newer than the row above, after `git fetch` in each repo. Repos not listed had nothing new.

| Folder | Upstream commits not yet in the monorepo |
|---|---|
| `libs/controls` | `b8a0b7d9` range calendar day numbers centred (#84) · `4c0248d8` Gauge DynamicResource on GaugeRange.Color (#81) · `6f3def68` range picker card hugs content on Android (#82) · `afb8c57d`/`8ff65303`/`24d469e5` Office editors: font fallback, HarfBuzz shaping, browser-safe pickers (#78) · `32167e63` Kanban drag over columns, picked files/images on net11.0 hosts · `7ccdb20a` Kanban drag copy elevation · `9565c880` MediaElement AirPlay and casting |
| `libs/httpserver` | `1a6292e` stop reporting a deliberately stopped listener as a fault (3.2.1) |
| `libs/mauiplatforms` | `8b6e5e7` Shiny Controls 3.1.1 on the web · `deca06b` NavigationPageHandler update |
| `libs/recogintelligence` | `822d85a` (+ merge `35967e9`) draw face guides before the first analyzed frame · `8ce6684` target .NET 11 and latest packages (the monorepo already retargeted, so expect overlap) |
| `libs/shiny` | `4a3b1dbd` InAppPurchases: serialize the StoreKit bridge build across iOS and tvOS |
| `docs` | `0cc0927e` → `96c77eda` (10 commits, Dec 4): Controls 3.1.0/3.1.1 and HttpServer 3.2.1 release notes and docs for the controls/httpserver commits above |
| `skills` | `abc54fb`/`b508abd` shiny-speech · `4b0248a`/`7ff2734` shiny-airplay (already here) · `7ce8521`/`4baed51` shiny-controls |

Rewrite this section whenever you check again.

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

If `git am` conflicts on files the consolidation rewrote (props, solutions, readmes), apply the rest and port those
hunks by hand. Build and test the library, then update its row above to the last upstream commit you brought in.
