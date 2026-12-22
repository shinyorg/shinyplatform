# CI and releases

Back to [AGENTS.md](../AGENTS.md).

## Workflow layout

GitHub only runs workflows from the root `.github/workflows/`, so each library's old workflows live there, renamed:

| File | What it is |
|---|---|
| `<library>-ci.yml` / `<library>-build.yml` | Build + test on PRs and on pushes to main. Never publishes. |
| `<library>-release.yml` | Tag-driven release: build, test, push to NuGet, GitHub release. |
| `<library>-deploy-blazor-sample.yml` | Publishes the library's Blazor sample to `samples/<library>/` on gh-pages. |
| `documentdb-admin-image.yml`, `documentdb-admin-extension.yml` | Docker images, called by `documentdb-release.yml` (or run by hand). |
| `docs.yml` | Builds `docs/` on PRs. On main (and daily, for scheduled blog posts) it publishes to the gh-pages root. |
| `_pages-publish.yml` | Reusable: replace one folder of gh-pages (the root for docs, `samples/<library>` for a sample). |

Conventions every library workflow follows (keep them when editing or adding one):

- `defaults.run.working-directory: libs/<library>`. Action inputs that take paths (`path:`, `context:`, `file:`,
  `hashFiles(...)`) are repo-root relative, so they're written `libs/<library>/...`.
- `push`/`pull_request` triggers filter on `libs/<library>/**`, the root `Directory.Build.props` (it changes every
  library's build) and the workflow file itself. Path filters don't
  apply to tag pushes, so tag triggers work alongside them.
- Workflow names are `'<library>: <Name>'` so the Actions list groups by library.
- Only `main` exists. The old repos' `v*`, `dev` and `preview` branch triggers were dropped.
- Lint with `actionlint` from the repo root. `.github/actionlint.yaml` declares the `xcode-27` runner label.

## Releasing

### Every library is tag-driven

Nothing reaches NuGet from a push to `main`: a library ships only when its `<library>/vX.Y.Z` tag is pushed. The tag is the version. Nothing gets bumped in the repo: untagged builds
are `0.0.0-dev` (`Version` in the root `Directory.Build.props`), and the release workflow stamps `-p:Version`
from the tag.

```bash
git tag httpserver/v3.3.0          # or httpserver/v3.3.0-beta.1 for a prerelease
git push origin httpserver/v3.3.0
```

Running `<library>: Release` by hand from the Actions tab is a dry run: it builds, tests and packs at the version you
give, but the NuGet login, the push and the GitHub release only run for a tag.
Releases only ship commits that are on `main` (the "Require main" step). Firebase has two lines: `firebase/vX.Y.Z`
(push) and `firebase/firestore-vX.Y.Z` (Firestore bindings, which needs a `firebase/v*` tag behind it).

To find a library's last release: `git describe --tags --match '<library>/v*' --abbrev=0`.

### mauiplatforms

Releases come from `mauiplatforms-build.yml` rather than a separate release workflow: tag `mauiplatforms/vX.Y.Z`
publishes that exact version and creates a GitHub release. Untagged builds are versioned
`<NextVersion>-preview.<run>` (`NextVersion` in `libs/mauiplatforms/Directory.Build.props`) and are never published.
The Skia-drawn backend (`Platform.Maui.Skia*`) is a second release line with its own version: tag
`mauiplatforms/skia-vX.Y.Z` runs only the workflow's `skia-release` job, which packs `mauiplatforms.skia.build.slnf` at
exactly that version (`SkiaReleaseVersion`; untagged builds are `<SkiaNextVersion>-…`). A `mauiplatforms/v*` tag never
publishes the Skia packages, and a skia tag never publishes tvOS or web. The Microsoft.Maui.Graphics backend
(`Platform.Maui.Graphics*`) and the Impeller backend (`Platform.Maui.Impeller*`, with its `Platform.Maui.Impeller.Native.*`
packages) are third and fourth lines, built the same way: tag `mauiplatforms/mg-vX.Y.Z` runs only `mg-release`
(`mauiplatforms.graphics.build.slnf`, `MgReleaseVersion` / `MgNextVersion`) and `mauiplatforms/impeller-vX.Y.Z` runs only
`impeller-release` (`mauiplatforms.impeller.build.slnf`, `ImpellerReleaseVersion` / `ImpellerNextVersion`), which first
fetches the natives pinned in `libs/mauiplatforms/eng/impeller/impeller.lock.json` and smoke-tests the packed packages
(`libs/mauiplatforms/tests/Impeller.PackageSmoke`). Four more lines work the same way: `mauiplatforms/tvos-vX.Y.Z` runs
only `tvos-release` (`mauiplatforms.tvos.build.slnf`, `TvOSReleaseVersion`; the `v` tags released tvOS with web until
0.9.4-beta, and a `v` tag now sets the tvOS and controls packages aside and publishes only web), `mauiplatforms/drawn-vX.Y.Z`
runs only `drawn-release` (`mauiplatforms.drawn.build.slnf`) and `mauiplatforms/themes-vX.Y.Z` only `themes-release`
(`mauiplatforms.themes.build.slnf`), both built on the newest `mauiplatforms/skia-v`, `impeller-v` and `mg-v` tags, and
`mauiplatforms/controls-vX.Y.Z` runs only `controls-release` (`mauiplatforms.controls.build.slnf`, built on the newest
`v`, `tvos-v`, `skia-v` and `drawn-v` tags). Tag builds skip tests and samples. The web samples aren't built by
pushes or releases: `mauiplatforms-web-samples.yml`, run by hand, builds and deploys them.

## Skills

Every skill lives in exactly one place: `skills/plugins/shiny/skills/<skill>/` (`SKILL.md` plus `reference/`). There
are no per-library copies and no sync step. Edit the skill in the same PR as the code it describes.

Users install the plugin straight from this repo: `claude plugin marketplace add shinyorg/shinyplatform`, then
`claude plugin install shiny@shiny`. The marketplace manifests are at the repo root (`.claude-plugin/marketplace.json`
and `.github/plugin/marketplace.json`, source `./skills/plugins/shiny`), because a marketplace has to sit at the root of
the repo it's added from. There is no mirror; whatever is on `main` is what users get.

Because merging publishes, a skill can describe API that hasn't shipped to NuGet yet. If that matters for a change,
land the skill update with (or after) the release.

Claude Code skills for working *on* this repo (MAUI DevFlow debugging, `run-appdevicebridge`) are a different thing:
they live in `.claude/skills/` and are never published.

## Pages (one site)

The repo serves one GitHub Pages site from the `gh-pages` branch:

```
/                       docs (docs.yml)
/samples/controls/      libs/controls/samples/Sample.Blazor
/samples/shiny/         libs/shiny/samples/Sample.Blazor
/samples/speech/        libs/speech/samples/BlazorSample
/samples/mediator/      libs/mediator/samples/Sample.Blazor
/samples/mauiplatforms/ libs/mauiplatforms/samples/SampleWeb (mauiplatforms-web-samples.yml, run by hand)
/samples/mauiplatforms/skia/ libs/mauiplatforms/samples/SampleSkia/SampleSkia.Web (same workflow, same artifact)
/samples/mauiplatforms/graphics/ libs/mauiplatforms/samples/SampleGraphics/SampleGraphics.Web (same)
/samples/mauiplatforms/impeller/ libs/mauiplatforms/samples/SampleImpeller/SampleImpeller.Web (same)
/samples/mauiplatforms/runner/ libs/mauiplatforms/tools/MauiWebRunner (same)
```

- `_pages-publish.yml` (script `.github/scripts/publish-pages.sh`) replaces only its own folder. The docs publish
  leaves `samples/`, `CNAME` and `.nojekyll` alone. All publishes run one at a time (`concurrency: gh-pages`).
- Pages only serves the **root** `404.html`, which is the docs'. So Blazor samples can't use the
  copy-`index.html`-to-`404.html` SPA fallback. `.github/scripts/blazor-route-shells.sh` writes an `index.html` copy
  at every static `@page` route instead. Routes with parameters (`{id}`) can't deep-link. Give the sample a static
  route, or link to a parent page.
- A sample's `<base href>` is `/samples/<library>/` (`BASE_HREF` in its workflow). `docs/src/consts.ts`
  `BLAZOR_SAMPLES` points at the same URLs.

## Secrets, permissions and repo settings

| Needed for | What |
|---|---|
| NuGet publishing (every release/build workflow except msbuildpermissions) | NuGet **trusted publishing** (`NuGet/login@v1`, user `aritchie`). A trusted publishing policy names the repo **and the workflow file**, so each `<library>-release.yml` (and `mauiplatforms-build.yml`) needs its own policy on nuget.org for this repo. The old repos' policies don't carry over. |
| msbuildpermissions publishing | `NUGETAPIKEY` secret (it never moved to trusted publishing) |
| documentdb admin images | `DOCKERHUB_USERNAME`, `DOCKERHUB_TOKEN` (GHCR uses `GITHUB_TOKEN`) |
| Pages | Settings → Pages → Source: Deploy from a branch → `gh-pages` / root; custom domain `www.shinylib.net` |
| `xcode-27` runner | the org-level larger runner with Xcode 27 (same as before) |

## Adding a library

1. `libs/<library>/` with its own `nuget.config` and a `Directory.Build.props` that starts by importing the root one
   (copy the `<Import>` line from any library; version, authors, icon and readme come from the root). Put only what differs from the root
   in it. Package versions go in the root `Directory.Packages.props`; no `global.json`, no library package file. Notes go in `.agents/libraries/<library>.md`, skills in
   `skills/plugins/shiny/skills/<skill>/`.
2. Add its projects to `shinyplatform.slnx` under a `/<library>/` solution folder, and write
   `<library>.slnf` (all of them) and `<library>.build.slnf` (what CI builds) at the repo root, both with
   `"path": "shinyplatform.slnx"`. Add both to the workflows' `paths:` filters.
3. Copy the closest existing pair of workflows (`httpserver-ci.yml` + `httpserver-release.yml` for tag-driven) and
   rename every `httpserver` to the new library.
4. Register the NuGet trusted publishing policy for the new release workflow file.
5. Add the library to the index in [AGENTS.md](../AGENTS.md), give it a docs section in
   `docs/src/content/docs/<section>/`, and give it a bug form (`.github/ISSUE_TEMPLATE/<library>-bug.yml`, copied from
   a similar library's, with the title prefix `[<library>] [Bug]: `). Add the library to the `Library` dropdown in
   `feature-request.yml` and to the matching `case` list in `.github/workflows/issue-labels.yml`, which labels issues
   `lib:<library>` from the title prefix or that dropdown.
