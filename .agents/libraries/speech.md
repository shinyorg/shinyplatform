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


## Blazor sample embedded in the docs ("Try It In Blazor")

The docs site (`docs/`, shinylib.net) hosts pages of `samples/BlazorSample` live inside documentation pages. The sample is deployed to `https://www.shinylib.net/samples/speech/` (`.github/workflows/speech-deploy-blazor-sample.yml` at the repo root); the docs load a page in an iframe with `<BlazorSample app="speech" route="<route>" />` (`docs/src/components/BlazorSample.astro`, sample URLs in `BLAZOR_SAMPLES` in `docs/src/consts.ts`). Pages embedded today: Speech, Chat, Aura and Settings (Agent is left out: CI builds without it).

- **`?embed=1`** makes `App.razor` swap `MainLayout` for `Layout/EmbedLayout.razor` (detected once by `Layout/EmbedMode.cs`, so in-app links stay embedded). EmbedLayout drops the sample's navigation and hides a page's first `<h1>` (the docs page has the title). Anything a page needs from `MainLayout` (a service host, a startup call) must be in EmbedLayout too.
- **`wwwroot/js/embed.js`** talks to the docs page over `postMessage`: it sends `shiny-embed:ready` and `{ type: 'shiny-embed:size', height, fill }`, and accepts `{ type: 'shiny-embed:theme', mode }` (put on `<html data-theme>`) and `{ type: 'shiny-embed:navigate', route }` (a sample route only) from shinylib.net / localhost. `?theme=` sets the starting scheme. The same protocol is used by every shinyorg sample — change it in all of them and in the docs component together.
- **Sizing:** The pages are a phone-style app screen, so EmbedLayout wraps them in `.page-content.demo-fill`: the docs keeps the frame at a fixed height and the screen scrolls inside it. It also restores saved cloud-provider credentials, as MainLayout does — keep the two in step. The app is dark-only, so its background is not made transparent. A page that scrolls itself marks its root `.demo-fill` and the docs keeps the frame at its fixed height instead.
- **Routes are a public contract.** The docs link these routes; renaming or removing a page breaks a docs page, so update `docs/` in the same change.
