# Shiny.Speech — Working Notes

> Notes for `libs/speech/` (the speech library). Read the root [AGENTS.md](../../AGENTS.md) first; this file adds what's specific here.
> Paths are relative to `libs/speech/` unless they start with `docs/`, `skills/`, `libs/` or `.github/` (repo root).

Guidance for maintaining this repo. Code lives in `src/`, the published Claude Code skill in
`skills/plugins/shiny/skills/` (repo root), and the public documentation site in is the monorepo's
`docs/` folder (rendered to https://shinylib.net/speech).

Shiny.Speech is a cross-platform speech-to-text / text-to-speech and audio capture/playback library
with pluggable cloud providers (Azure, OpenAI, ElevenLabs, Microsoft.Extensions.AI) plus native
on-device recognition.

## Documentation site

The public docs live in the monorepo's `docs/` folder (Astro / Starlight).

- Feature pages: `src/content/docs/speech/*.mdx` (e.g. `architecture.mdx`, `azure.mdx`,
  `openai.mdx`, `elevenlabs.mdx`, `microsoft-ai.mdx`, `custom-provider.mdx`).
- Release notes: `src/content/docs/speech/release-notes.mdx`.
- Menu (sidebar): `src/sidebar-topics.mjs` — add/update the relevant node when you add a feature page.

### Required updates for EVERY fix & feature

A change is not "done" until these are in sync:

1. **README.md** (repo root) — reflect new/changed behavior.
2. **Skill** (`skills/plugins/shiny/skills/` (repo root)) — the agent-facing "how to generate correct code" doc; update the trigger
   keyword list when a new provider / public API is introduced.
3. **Docs site** — update the relevant feature page and add a **release note**.

### Release notes

Notes use the `<RN>` component (`import RN from '/src/components/ReleaseNote.astro'`), with
`type="feature|enhancement|fix|chore"` and an optional `breaking` flag. Group under a `## v2`-style
version heading; newest version section stays at the top. Use a `### <version> - TBD` heading for
unreleased work and promote it to a dated heading (`### 2.1 - May 21, 2026`) when cutting the
release.

## Blog posts (only when explicitly requested)

Follow [.agents/blog-posts.md](../blog-posts.md). Use `<NugetBadge name="Shiny.Speech" />` for this library.

