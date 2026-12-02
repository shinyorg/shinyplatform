# Blog posts

Back to [AGENTS.md](../AGENTS.md).

**Only when the user explicitly asks.** Never write a post as part of a fix or feature. When asked to blog
something, write **two** posts: first the docs-site version, then an adaptation for the personal blog.

## 1. Docs site: `docs/`

- File: `docs/src/content/docs/blog/YYYY/MM/<slug>.mdx` (current year/month; create the month folder if needed).
- Frontmatter:
  ```yaml
  ---
  title: '...'
  description: '...'
  date: YYYY-MM-DD
  authors:
    - allanritchie
  tags:
    - Release        # or Feature, AI, etc.
  ---
  ```
- Body is MDX. Reuse components where they help, e.g. `import NugetBadge from '/src/components/NugetBadge.astro';` then
  `<NugetBadge name="Shiny.Mediator" />`, naming the package the post is about (for the Shiny client, the module
  package, e.g. `Shiny.Jobs`).
- Voice: product / release-note tone. What shipped, breaking changes, code samples, how to use it.
- **No hero image** on this site.
- Run `npm run build` in `docs/` before calling it done.

## 2. Personal blog: `~/Desktop/dev/blog` (separate repo, not in the monorepo)

- File: `src/content/blog/YYYY/MM/<slug>.mdx` (note: `content/blog`, not `content/docs/blog`).
- Frontmatter (different schema, see that repo's `src/content.config.ts`):
  ```yaml
  ---
  title: '...'
  description: '...'
  pubDate: 'Mon DD YYYY'                          # e.g. 'Jun 15 2026'
  heroImage: '../../../../assets/<slug>-hero.svg'
  tags: ['Shiny', '.NET']                         # add '.NET MAUI', 'Controls', ... as fits
  ---
  ```
- Voice: rework the docs post into a personal, first-person story ("Here's something that shouldn't be hard but
  is…", "So I built…"). Put the story and motivation up front, not a dry changelog.
- **A hero image is required:** `src/assets/<slug>-hero.svg`
  - SVG, `viewBox="0 0 1200 630"`, `width="1200" height="630"`.
  - House style: dark navy/indigo gradient background (`#0f172a` → `#1e1b4b`), cyan/green/violet accent gradients,
    subtle glow filters, the feature name as the headline. Start from an existing one (e.g. `datasync-hero.svg`,
    `documentdb-orleans-hero.svg`).
