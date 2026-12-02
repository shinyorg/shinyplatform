# Shiny.Health — Working Notes

> Notes for `libs/health/` (the health library). Read the root [AGENTS.md](../../AGENTS.md) first; this file adds what's specific here.
> Paths are relative to `libs/health/` unless they start with `docs/`, `skills/`, `libs/` or `.github/` (repo root).

Guidance for maintaining this repo. Code lives in `src/`, tests in `tests/`, the published Claude
Code skill in `skills/plugins/shiny/skills/` (repo root), and the public documentation site in is the monorepo's
`docs/` folder (rendered to https://shinylib.net/health).

`Shiny.Health` is a unified cross-platform health data API for .NET MAUI over Apple HealthKit and
Android Health Connect.

## Documentation site

The public docs live in the monorepo's `docs/` folder (Astro / Starlight).

- Feature pages: `src/content/docs/health/*.mdx` (e.g. `reading.mdx`, `writing.mdx`,
  `observing.mdx`, `platform-notes.mdx`).
- Release notes: `src/content/docs/health/release-notes.mdx`.
- Menu (sidebar): `src/sidebar-topics.mjs` — add/update the relevant node when you add a feature page.

### Required updates for EVERY fix & feature

A change is not "done" until these are in sync:

1. **readme.md** (repo root) — packed into the NuGet package; reflect new/changed behavior.
2. **Skill** (`skills/plugins/shiny/skills/` (repo root)) — the agent-facing "how to generate correct code" doc; update the trigger
   keyword list when a new public `DataType` / API is introduced.
3. **Docs site** — update the relevant feature page and add a **release note**.

### Release notes

Notes use the `<RN>` component (`import RN from '/src/components/ReleaseNote.astro'`), with
`type="feature|enhancement|fix|chore"`, an optional `breaking` flag, and an optional
`platform="iOS|Android"` for platform-specific notes. Newest version section stays at the top; use
an `### <version> - TBD` heading for unreleased work and promote it to a dated heading
(`### 1.1.0 - June 14, 2026`) when cutting the release.

## Blog posts (only when explicitly requested)

Follow [.agents/blog-posts.md](../blog-posts.md). Use `<NugetBadge name="Shiny.Health" />` for this library.

