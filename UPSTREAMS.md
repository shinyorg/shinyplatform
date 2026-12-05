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
| `libs/controls` | [shinyorg/controls](https://github.com/shinyorg/controls) | `main` | `9565c88083c85367b2f8ebba41ec7c408db61c3d` | 2026-12-04 | MediaElement: AirPlay and casting (iOS, Mac Catalyst, macOS, Windows, Blazor) |
| `libs/documentdb` | [shinyorg/DocumentDb](https://github.com/shinyorg/DocumentDb) | `main` | `eec1d8be716c65b8341359c4573bc2da1f6805b0` | 2026-11-27 | Merge branch 'main' of https://github.com/shinyorg/DocumentDb |
| `libs/efcore` | [shinyorg/efcore](https://github.com/shinyorg/efcore) | `v1` | `89c15e04ecf81fefa7b5c5c99e0b5e424bf9dcf3` | 2026-11-07 | Update readme.md |
| `libs/extensions` | [shinyorg/extensions](https://github.com/shinyorg/extensions) | `v6` | `eb8cc3642656d05cf9f8e85331035ad350078537` | 2026-11-17 | Fix nullable primitive JSON serialization |
| `libs/firebase` | [shinyorg/firebase](https://github.com/shinyorg/firebase) | `main` | `e21cbbe91030549c02a6cfd05496fc75dda7e469` | 2026-12-02 | Remove the Firestore emulator samples |
| `libs/health` | [shinyorg/Health](https://github.com/shinyorg/Health) | `main` | `7006d344887f64e8fe828ca0751a7062c04a4b3f` | 2026-11-29 | Updates |
| `libs/httpserver` | [shinyorg/httpserver](https://github.com/shinyorg/httpserver) | `main` | `1a6292e882567dec45b949628d45fa256b39055b` | 2026-12-04 | Stop reporting a listener that was stopped on purpose as a fault |
| `libs/hubs` | [shinyorg/hubs](https://github.com/shinyorg/hubs) | `main` | `3b1d827793696da62edc44228bd6a3e61679f2a7` | 2026-11-30 | Client calls start after the pushes sent before them |
| `libs/localizegen` | [shinyorg/localizegen](https://github.com/shinyorg/localizegen) | `main` | `e4e0ba4e548f5709091f76b14687f86443e04792` | 2026-11-13 | Update README.md |
| `libs/mauiplatforms` | [shinyorg/mauiplatforms](https://github.com/shinyorg/mauiplatforms) | `main` | `deca06b7a13a65512beac0a0eb6f3a5e33502879` | 2026-12-04 | Update NavigationPageHandler.cs |
| `libs/mauishell` | [shinyorg/mauishell](https://github.com/shinyorg/mauishell) | `main` | `e285580fac9ce9c8dbd11cd0d1a3a817c79f62cf` | 2026-11-24 | Generator: trim-safe AI tools, nullable optional reference parameters; docs: AI extensions are opt-in |
| `libs/mediator` | [shinyorg/mediator](https://github.com/shinyorg/mediator) | `main` | `de59f7142245ed595d7e3975988bee8c022fdc04` | 2026-12-02 | Remove Shiny.Mediator.HttpTransferBroadcast |
| `libs/msbuildpermissions` | [shinyorg/msbuildpermissions](https://github.com/shinyorg/msbuildpermissions) | `main` | `e8e25d2b54aabb7c0e3405abaa74c730c9c476c5` | 2026-03-25 | Update Shiny.Permissions.MSBuild.slnx |
| `libs/music` | [shinyorg/music](https://github.com/shinyorg/music) | `v4` | `49f1386b4a8f7521dc8689c764c45aec11bed6e6` | 2026-10-26 | Update README.md |
| `libs/obd` | [shinyorg/obd](https://github.com/shinyorg/obd) | `main` | `c47fd117ca6f7d53df9d3272e9c006b5aff2b803` | 2026-11-24 | Updates |
| `libs/pushextensions` | [shinyorg/pushextensions](https://github.com/shinyorg/pushextensions) | `main` | `c325f46adcbde8df2aede62e96d026b71a1d242d` | 2026-10-26 | Add cross-platform notification images |
| `libs/recogintelligence` | [shinyorg/recogintelligence](https://github.com/shinyorg/recogintelligence) | `main` | `8ce66845d40ae312027b7a3dae57eecc797116a2` | 2026-12-04 | Target .NET 11 and update to the latest packages |
| `libs/shiny` | [shinyorg/shiny](https://github.com/shinyorg/shiny) | `main` | `4a3b1dbd8cb49e0ed001aaa9f4229907f6820847` | 2026-12-03 | InAppPurchases: serialize the StoreKit bridge build across iOS and tvOS |
| `libs/speech` | [shinyorg/speech](https://github.com/shinyorg/speech) | `main` | `9c3b3dc5d0f43e2de3be8962670f165967797f44` | 2026-12-03 | Whisper: give each app only its own platform's natives |
| `docs` | [shinyorg/documentation](https://github.com/shinyorg/documentation) | `main` | `96c77edaa3b130b339fdb6bd33bad90d6c184226` | 2026-12-04 | Updates (without its Shiny.Speech.Parakeet page, see below) |
| `skills` | [shinyorg/skills](https://github.com/shinyorg/skills) | `main` | `4baed51b9c38786ca493969f48f273e63e0c1293` | 2026-12-04 | Merge pull request #533 from shinyorg/update-skills-controls-main |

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

## Pending upstream (checked 2026-12-04)

Upstream work not yet in the monorepo after the 2026-12-04 sync. Every other repo is fully synced.

| Folder | What's left, and why |
|---|---|
| `docs` | The `Shiny.Speech.Parakeet` parts of documentation `96c77eda` (`speech/parakeet.mdx`, its speech release note and sidebar entry). The package exists only as uncommitted work in the local `shinyorg/speech` clone, so the docs wait for the code. |
| `libs/recogintelligence` | From `8ce6684`, the package bumps the monorepo didn't take: ORT 1.32.0, SkiaSharp 4.159, `Xamarin.GooglePlayServices.MLKit.Text.Recognition` 119.0.2 (the root pins are 1.31.1, 4.158 and 119.0.1.9, and moving them changes every library on them). Shiny camera/controls 3.1.0 is in, as a recogintelligence-scoped pin. |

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

**Don't `git am --abort` partway through a series:** it rewinds to before the *first* patch, dropping the ones that
already applied. Resolve the failing patch (or apply it with `git apply` and commit by hand), then `git am --continue`.
`error: sha1 information is lacking` means a file in that patch was rewritten in the monorepo (renamed, retargeted,
paths changed): exclude it, apply the rest, and port that file's hunks by hand.

If `git am` conflicts on files the consolidation rewrote (props, solutions, readmes), apply the rest and port those
hunks by hand. Build and test the library, then update its row above to the last upstream commit you brought in.
