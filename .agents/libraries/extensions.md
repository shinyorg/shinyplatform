# CLAUDE.md

> Notes for `libs/extensions/` (the extensions library). Read the root [AGENTS.md](../../AGENTS.md) first; this file adds what's specific here.
> Paths are relative to `libs/extensions/` unless they start with `docs/`, `skills/`, `libs/` or `.github/` (repo root).

Guidance for Claude Code when working in this repository.

## What this is

**Shiny.Extensions** — a set of standalone .NET libraries (most ship as source generators) that are independent of the main Shiny client stack. Repo: `https://github.com/shinyorg/shinyplatform`. Packages are AOT/trim-clean where possible (`IsAotCompatible` is on for shipping libraries; source generators target `netstandard2.0`).

- Target framework: `net11.0` (see `Directory.Build.props`, `BaseTargetFramework`).
- **Versioning: the release tag is the version.** Push `extensions/vX.Y.Z` (or `extensions/vX.Y.Z-beta.1`) (running `extensions: Release` by hand is a dry run); `extensions-release.yml` builds at that version, pushes to NuGet and creates the GitHub release. Untagged builds are `0.0.0-dev`; nothing is bumped in the repo, and pushes to `main` never publish.
- Packages are produced on `Release` builds (`GeneratePackageOnBuild`).

## Layout

- `src/` — shipping libraries (each has a matching `*.SourceGenerators` project where relevant)
- `tests/` — xUnit test projects (`*.Tests`) plus Reflector benchmarks
- `samples/` — runnable samples (`Sample`, `Sample.Maui`, `Sample.CopilotConsole`, `Reflector`)
- `skills/plugins/shiny/skills/` (repo root) — Claude Code skills, part of the single `shiny` plugin
- `readme.md` — the NuGet/GitHub readme (also packed via `PackageReadmeFile`)

## Build & test

```bash
dotnet build extensions.build.slnf          # build the shipping set
dotnet test extensions.slnf      # run all test projects
```

## Library ↔ docs ↔ skill map

Every shipping library has a documentation area and (almost always) a local skill. When you change a library, the readme, its skill, and its docs must move together — see the workflow rules below.

| `src/` project | Docs area (`docs/src/content/docs/`) | Skill (`skills/plugins/shiny/skills/` (repo root)) |
| --- | --- | --- |
| `Shiny.Extensions.DependencyInjection` | `di/` | `shiny-di` |
| `Shiny.Extensions.Reflector` | `reflector/` | `shiny-reflector` |
| `Shiny.Extensions.Serialization` | `serialization/` | `shiny-serialization` |
| `Shiny.Extensions.Stores` | `stores/` | `shiny-stores` |
| `Shiny.Extensions.MauiHosting` | `mauihost/` | `shiny-maui-hosting` |
| `Shiny.Extensions.BlazorHosting` | `blazorhost/` | `shiny-blazor-hosting` |
| `Shiny.Extensions.Reactive` | — | — |

The docs live in an Astro/Starlight site at `docs` (source, not the built `shinyorg.github.io`). The sidebar/menu is defined in `docs/src/sidebar-topics.mjs`.

## Workflow rules (always apply when changing a library)

When you fix or add behavior in any `src/` library, do **all** of the following as part of the same change — do not stop at the code:

1. **Update `readme.md`** — keep the repo/NuGet readme accurate for the change.
2. **Update the local skill** in `skills/plugins/shiny/skills/<skill>/SKILL.md` (repo root) for the matching library (see map above) so the generated guidance matches the new behavior, attributes, APIs, and triggers.
3. **Update the Shiny docs** at `docs` — edit the matching docs area's `.mdx` content to reflect the fix/behavior.
4. **New feature → add a menu node** in `docs/src/sidebar-topics.mjs` under the correct library entry (a new page link). Existing-behavior fixes don't need a new node.
5. **Add a release note** in the matching `…/release-notes.mdx` — rules below.

## Release notes

Release notes live at `docs/src/content/docs/<area>/release-notes.mdx`.

**Format** (newest first):

```mdx
## v5                                  ← grouped by major version
### 5.1 - June 14, 2026                ← Major.Minor (append .Patch only when non-zero, e.g. 1.3.1)
<RN type="feature">Description</RN>
<RN type="enhancement">Description</RN>
<RN type="fix" breaking={true}>Description</RN>
<RN type="fix" githubNumber={1}>Description (links the GitHub issue/PR)</RN>
```

`type` is one of `feature | enhancement | fix | chore`. Add `breaking={true}` for breaking changes. The `<RN>` component is imported at the top of each file: `import RN from '/src/components/ReleaseNote.astro';`.

**Which version does a note go against?** The version the next `extensions/v*` tag will carry: find the last release with `git describe --tags --match 'extensions/v*' --abbrev=0` and go up a patch, minor or major as the change warrants. Render the heading as `Major.Minor`, adding the patch segment only when it is non-zero.

**Where to put the note:**

- If a `### <version> - TBD` heading exists at the top of the file → append the new `<RN>` line to it.
- If not (the top entry already has a date, so it shipped) → create the next version's entry with the date set to **`TBD`**: bump the patch for fixes, the minor for features, and the major only when that's the planned release (currently **v7**).
- Create the `## v{major}` group heading too if this is the first entry for a new major version.
- When a release is tagged, its `TBD` headings (in every area that has one) get promoted to the release date (`2026-06-14` form → `June 14, 2026`).

## Releasing

Versions come from git tags (see [RELEASING.md](../../RELEASING.md)):

- Push an `extensions/v7.0.0` (or `extensions/v7.0.0-beta.1`) tag on a `main` commit, or run **extensions: Release** by hand (a dry run). `extensions-release.yml` runs every `tests/*.Tests` project, builds `extensions.build.slnf` with `-p:Version=<tag>`, pushes every package (`.nupkg` + `.snupkg`) to NuGet and creates a GitHub release. A `-suffix` makes both prerelease. Every package ships at the same version.
- **CI** (`extensions-build.yml`) tests and builds pushes and PRs that touch `libs/extensions/**`, and publishes nothing.
- Skills live in `skills/plugins/shiny/skills/` at the repo root; merging to `main` publishes them.
- Untagged builds are `0.0.0-dev` (root `Directory.Build.props`).
