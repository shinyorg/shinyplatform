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
| `libs/controls` | [shinyorg/controls](https://github.com/shinyorg/controls) | `main` | `87863af050fa1f74181b57f245f50ffe3a5a0636` | 2026-12-09 | BorderBeam gets palettes, a length ratio, inner glow and outer halo, a breathing pulse, IsActive and press/focus feedback on both hosts |
| `libs/documentdb` | [shinyorg/DocumentDb](https://github.com/shinyorg/DocumentDb) | `main` | `eec1d8be716c65b8341359c4573bc2da1f6805b0` | 2026-11-27 | Merge branch 'main' of https://github.com/shinyorg/DocumentDb |
| `libs/efcore` | [shinyorg/efcore](https://github.com/shinyorg/efcore) | `v1` | `89c15e04ecf81fefa7b5c5c99e0b5e424bf9dcf3` | 2026-11-07 | Update readme.md |
| `libs/extensions` | [shinyorg/extensions](https://github.com/shinyorg/extensions) | `v6` | `eb8cc3642656d05cf9f8e85331035ad350078537` | 2026-11-17 | Fix nullable primitive JSON serialization |
| `libs/firebase` | [shinyorg/firebase](https://github.com/shinyorg/firebase) | `main` | `e21cbbe91030549c02a6cfd05496fc75dda7e469` | 2026-12-02 | Remove the Firestore emulator samples |
| `libs/health` | [shinyorg/Health](https://github.com/shinyorg/Health) | `main` | `7006d344887f64e8fe828ca0751a7062c04a4b3f` | 2026-11-29 | Updates |
| `libs/httpserver` | [shinyorg/httpserver](https://github.com/shinyorg/httpserver) | `main` | `1a6292e882567dec45b949628d45fa256b39055b` | 2026-12-04 | Stop reporting a listener that was stopped on purpose as a fault |
| `libs/hubs` | [shinyorg/hubs](https://github.com/shinyorg/hubs) | `main` | `88c689f99c0cdba15647f99058e53c49e6b20592` | 2026-12-09 | Tests: wait on the process clock, not the wall clock |
| `libs/localizegen` | [shinyorg/localizegen](https://github.com/shinyorg/localizegen) | `main` | `e4e0ba4e548f5709091f76b14687f86443e04792` | 2026-11-13 | Update README.md |
| `libs/mauiplatforms` | [shinyorg/mauiplatforms](https://github.com/shinyorg/mauiplatforms) | `main` | `4f1f71a71e7e32ae89c56a905ebd1cdb7ce60bb8` | 2026-12-09 | Web hosts: the iOS keyboard no longer closes as soon as it opens on an entry |
| `libs/mauishell` | [shinyorg/mauishell](https://github.com/shinyorg/mauishell) | `main` | `e285580fac9ce9c8dbd11cd0d1a3a817c79f62cf` | 2026-11-24 | Generator: trim-safe AI tools, nullable optional reference parameters; docs: AI extensions are opt-in |
| `libs/mediator` | [shinyorg/mediator](https://github.com/shinyorg/mediator) | `main` | `de59f7142245ed595d7e3975988bee8c022fdc04` | 2026-12-02 | Remove Shiny.Mediator.HttpTransferBroadcast |
| `libs/msbuildpermissions` | [shinyorg/msbuildpermissions](https://github.com/shinyorg/msbuildpermissions) | `main` | `e8e25d2b54aabb7c0e3405abaa74c730c9c476c5` | 2026-03-25 | Update Shiny.Permissions.MSBuild.slnx |
| `libs/music` | [shinyorg/music](https://github.com/shinyorg/music) | `v4` | `49f1386b4a8f7521dc8689c764c45aec11bed6e6` | 2026-10-26 | Update README.md |
| `libs/obd` | [shinyorg/obd](https://github.com/shinyorg/obd) | `main` | `c47fd117ca6f7d53df9d3272e9c006b5aff2b803` | 2026-11-24 | Updates |
| `libs/pushextensions` | [shinyorg/pushextensions](https://github.com/shinyorg/pushextensions) | `main` | `c325f46adcbde8df2aede62e96d026b71a1d242d` | 2026-10-26 | Add cross-platform notification images |
| `libs/recogintelligence` | [shinyorg/recogintelligence](https://github.com/shinyorg/recogintelligence) | `main` | `8ce66845d40ae312027b7a3dae57eecc797116a2` | 2026-12-04 | Target .NET 11 and update to the latest packages |
| `libs/shiny` | [shinyorg/shiny](https://github.com/shinyorg/shiny) | `main` | `97aa6bb64dd88cef9e19b20db2ed0ff41b75aeee` | 2026-12-04 | Create media-broadcasting.md |
| `libs/speech` | [shinyorg/speech](https://github.com/shinyorg/speech) | `main` | `5ce718edfdd93f16b8de4d32f7b4460a51b12294` | 2026-12-08 | Build the Parakeet native framework on the Xcode 27 runner |
| `docs` | [shinyorg/documentation](https://github.com/shinyorg/documentation) | `main` | `85ec10f9143d4e3aafa2126382706e65855abe4a` | 2026-12-09 | Impeller and Maui.Graphics post: playground link at the top; Impeller's packages are on NuGet now |
| `skills` | [shinyorg/skills](https://github.com/shinyorg/skills) | `main` | `7372567f6c3b46a576b25d9609026368bbddc6d0` | 2026-12-09 | Merge pull request #537 from shinyorg/update-skills-controls-main |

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
  Samples workflow). Upstream's `mg-v*` and `impeller-v*` tags are `mauiplatforms/mg-v*` and `mauiplatforms/impeller-v*`
  here, its `graphics.slnf` / `impeller-release.slnf` / `impeller.slnf` are `mauiplatforms.graphics.build.slnf` /
  `mauiplatforms.impeller.build.slnf` / `mauiplatforms.impeller.slnf`, and `web-samples.yml` is
  `mauiplatforms-web-samples.yml` (publishing to `samples/mauiplatforms` through `_pages-publish.yml`).

## Pending upstream (checked 2026-12-09)

Nothing: every folder is synced through its row above. When you check again and find newer upstream commits, list
here what's left and why.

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
