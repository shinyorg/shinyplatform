# Shiny MAUI Shell — Working Notes

> Notes for `libs/mauishell/` (the mauishell library). Read the root [AGENTS.md](../../AGENTS.md) first; this file adds what's specific here.
> Paths are relative to `libs/mauishell/` unless they start with `docs/`, `skills/`, `libs/` or `.github/` (repo root).

Guidance for maintaining this repo. Code lives in `src/`, the published Claude Code skill in
`skills/plugins/shiny/skills/` (repo root), and the public documentation site in is the monorepo's
`docs/` folder (rendered to https://shinylib.net/mauishell).

Shiny MAUI Shell layers ViewModel-first navigation, dialogs, viewmodel lifecycle, and
source-generated routes on top of .NET MAUI Shell.

## Documentation site

The public docs live in the monorepo's `docs/` folder (Astro / Starlight).

- Feature pages: `src/content/docs/mauishell/*.mdx` (e.g. `navigation.mdx`, `dialogs.mdx`,
  `lifecycle.mdx`, `sourcegen.mdx`, `ai.mdx`).
- Release notes: `src/content/docs/mauishell/release-notes.mdx`.
- Menu (sidebar): `src/sidebar-topics.mjs` — the MAUI Shell node lives under the **App Essentials**
  topic; add/update entries when you add a feature page.

### Required updates for EVERY fix & feature

A change is not "done" until these are in sync:

1. **readme.md** (repo root) — packed into the NuGet package; reflect new/changed behavior.
2. **Skill** (`skills/plugins/shiny/skills/` (repo root)) — the agent-facing "how to generate correct code" doc; update the trigger
   keyword list when a new public API / source-gen attribute is introduced.
3. **Docs site** — update the relevant feature page and add a **release note**.

### Release notes

Notes use the `<RN>` component (`import RN from '/src/components/ReleaseNote.astro'`), with
`type="feature|enhancement|fix|chore"` and an optional `breaking` flag. Group under a `## v6`-style
version heading; newest version section stays at the top. Use a `### <version> - TBD` heading for
unreleased work and promote it to a dated heading (`### v6.2.0 - June 4, 2026`) when cutting the
release. Add a `### Migration from <prev>` block for breaking changes.

## Blog posts (only when explicitly requested)

Follow [.agents/blog-posts.md](../blog-posts.md). Use `<NugetBadge name="Shiny.Maui.Shell" />` for this library.

## Releasing

`main` is the only long-lived branch. Versions come from git tags, not the repo:

- Push a `v7.1.0` (or `v7.1.0-beta1`) tag, (a manual run of the workflow is a dry run that only builds, tests and packs). It builds
  `mauishell.build.slnf` with `-p:Version=<tag>`, pushes the packages to NuGet (trusted publishing) and creates a GitHub release
  with the `.nupkg` files attached and generated notes. A `-suffix` makes both prerelease.
- **CI** (`ci.yml`) builds and runs the unit tests on every push / PR to `main`; it publishes nothing.
- Local builds are stamped `0.0.1-local` (`Directory.Build.props`).
- Promote the docs release-note heading from `TBD` to the release date when you tag.
