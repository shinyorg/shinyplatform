# CI and releases

Back to [AGENTS.md](../AGENTS.md).

## Workflow layout

GitHub only runs workflows from the root `.github/workflows/`, so each library's old workflows live there, renamed:

| File | What it is |
|---|---|
| `<library>-ci.yml` / `<library>-build.yml` | Build + test on PRs and on pushes to main. For "push to main" libraries, `build.yml` also publishes to NuGet. |
| `<library>-release.yml` | Tag-driven release: build, test, push to NuGet, GitHub release, then skills sync. |
| `<library>-deploy-blazor-sample.yml` | Publishes the library's Blazor sample to `samples/<library>/` on gh-pages. |
| `documentdb-admin-image.yml`, `documentdb-admin-extension.yml` | Docker images, called by `documentdb-release.yml` (or run by hand). |
| `docs.yml` | Builds `docs/` on PRs. On main (and daily, for scheduled blog posts) it publishes to the gh-pages root. |
| `skills-sync.yml` | For the libraries that sync skills on every change (listed in the file): calls `_sync-skills.yml`. |
| `skills-mirror.yml` | Mirrors `skills/` to shinyorg/skills on every change to `skills/`. |
| `_sync-skills.yml` | Reusable: copy `libs/<library>/skills/*` into `skills/plugins/shiny/skills/` and open a PR. |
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

### Tag-driven libraries (actors, appdevicebridge, controls, documentdb, firebase, httpserver, hubs, mauishell, mediator, obd, shiny)

The tag is the version. Nothing gets bumped in the repo.

```bash
git tag httpserver/v3.3.0          # or httpserver/v3.3.0-beta.1 for a prerelease
git push origin httpserver/v3.3.0
```

Or run `<library>: Release` by hand from the Actions tab with a version: it creates the tag on the commit it built.
Releases only ship commits that are on `main` (the "Require main" step). Firebase has two lines: `firebase/vX.Y.Z`
(push) and `firebase/firestore-vX.Y.Z` (Firestore bindings, which needs a `firebase/v*` tag behind it).

To find a library's last release: `git describe --tags --match '<library>/v*' --abbrev=0`.

### "Push to main" libraries (aspire, aspnet, efcore, extensions, health, localizegen, msbuildpermissions, music, pushextensions, recogintelligence, speech)

`<library>-build.yml` publishes on every push to main that touches the library, with `--skip-duplicate`. So a new
NuGet version only appears when the computed version changes:

- **nbgv** libraries (`libs/<library>/version.json`): `pathFilters: ["."]` means only commits under that library
  move its version height. Tags in `publicReleaseRefSpec` are `<library>/v…`. Bump `version` in `version.json` to
  start a new version line.

### mauiplatforms

Every push to main publishes `<NextVersion>-preview.<run>` (`NextVersion` in `libs/mauiplatforms/Directory.build.props`).
Tag `mauiplatforms/vX.Y.Z` publishes that exact version and creates a GitHub release.

### devflow

No CI yet (the old repo had none).

## Skills

The library owns its skills: edit `libs/<library>/skills/<skill>/`, never `skills/plugins/shiny/skills/` (the next
sync overwrites it).

1. `_sync-skills.yml` copies the library's skills into the plugin and opens (or updates) the PR
   `skills/sync-<library>`. It runs:
   - as the last job of a **tag-driven** library's release, so published skills always describe a shipped version;
   - from `skills-sync.yml` for the libraries listed there, on any change to their skills on main;
   - by hand: Actions → `skills: Sync from library` → library name.
2. Merging the PR changes `skills/`, and `skills-mirror.yml` copies `skills/` over shinyorg/skills `main` as one
   normal commit. shinyorg/skills stays where `claude plugin marketplace add shinyorg/skills` points, but it's
   read-only from now on.

## Pages (one site)

The repo serves one GitHub Pages site from the `gh-pages` branch:

```
/                       docs (docs.yml)
/samples/controls/      libs/controls/samples/Sample.Blazor
/samples/shiny/         libs/shiny/samples/Sample.Blazor
/samples/speech/        libs/speech/samples/BlazorSample
/samples/mediator/      libs/mediator/samples/Sample.Blazor
/samples/mauiplatforms/ libs/mauiplatforms/samples/SampleWeb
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
| NuGet publishing (every release/build workflow except msbuildpermissions) | NuGet **trusted publishing** (`NuGet/login@v1`, user `aritchie`). A trusted publishing policy names the repo **and the workflow file**, so each `<library>-release.yml` / `<library>-build.yml` needs its own policy on nuget.org for this repo. The old repos' policies don't carry over. |
| msbuildpermissions publishing | `NUGETAPIKEY` secret (it never moved to trusted publishing) |
| skills mirror | `SKILLS_REPO_TOKEN`: a token with contents write on shinyorg/skills |
| documentdb admin images | `DOCKERHUB_USERNAME`, `DOCKERHUB_TOKEN` (GHCR uses `GITHUB_TOKEN`) |
| skills / release-notes PRs | Settings → Actions → General → "Allow GitHub Actions to create and approve pull requests" |
| Pages | Settings → Pages → Source: Deploy from a branch → `gh-pages` / root; custom domain `www.shinylib.net` |
| `xcode-27` runner | the org-level larger runner with Xcode 27 (same as before) |

PRs opened with `GITHUB_TOKEN` don't trigger other workflows. That's fine for the skills and release-notes PRs,
which have no CI of their own.

## Adding a library

1. `libs/<library>/` with its own `global.json`, `Directory.Packages.props`, `nuget.config` and a
   `Directory.Build.props` that starts by importing the root one (copy the `<Import>` line from any library).
   Optional: `skills/`, a `CLAUDE.md` with library-specific notes.
2. Add its projects to `shinyplatform.slnx` under a `/<library>/` solution folder, and write
   `libs/<library>/<library>.slnf` (all of them) and `build.slnf` (what CI builds), both with
   `"path": "../../shinyplatform.slnx"`.
3. Copy the closest existing pair of workflows (`httpserver-ci.yml` + `httpserver-release.yml` for tag-driven) and
   rename every `httpserver` to the new library.
4. Register the NuGet trusted publishing policy for the new release workflow file.
5. Add the library to the index in [AGENTS.md](../AGENTS.md), give it a docs section in
   `docs/src/content/docs/<section>/`, and give it issue forms (`.github/ISSUE_TEMPLATE/<library>-bug.yml` and
   `-feature.yml`, labelled `lib:<library>`), or add it to the dropdown in `other-bug.yml` / `other-feature.yml`.
