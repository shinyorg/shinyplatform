# Shiny Platform (shinyorg/shinyplatform) - trial

Every shinyorg library, the shinylib.net docs and the `shiny` AI skills plugin in one repo. Each library keeps its own
versioning and releases on its own.

```
shinyplatform.slnx    one solution for everything; libs/<library>/<library>.slnf filters it per library
Directory.Build.props shared build defaults; each library's own props imports it and overrides
libs/<library>/       each former repo, with its full history (src, tests, samples, notes)
docs/                 shinylib.net (formerly shinyorg/documentation)
skills/               the shiny plugin (formerly shinyorg/skills, now mirrored there)
.github/workflows/    all CI - <library>-*.yml, docs.yml, skills-*.yml, shared _*.yml
```

- Built with `git filter-repo --to-subdirectory-filter`, so `git log -- libs/<library>` and `git blame` still show
  the original history. Tags were renamed `<library>/<tag>` (e.g. `httpserver/v3.2.0`).
- Each library still builds on its own (its own `global.json`, `Directory.Build.props`, `Directory.Packages.props`).
- Agents (and people): start at [AGENTS.md](AGENTS.md).

## Status

- [x] Import every repo + docs with history
- [x] CI: per-library workflows at the root with path filters and `<library>/v*` release tags
- [x] Skills: release-gated sync into `skills/`, and the mirror to shinyorg/skills
- [x] Pages: docs at the root of gh-pages, web samples under `/samples/<library>/`
- [x] Root AGENTS.md + references in `.agents/`
- [ ] Repo settings and secrets before CI can run (see [.agents/ci-and-releases.md](.agents/ci-and-releases.md#secrets-permissions-and-repo-settings)),
      including a NuGet trusted publishing policy per release workflow
- [x] Root `.github` community files: one FUNDING, CODE_OF_CONDUCT and PR template; issue forms per library; one MIT LICENSE
- [x] One `shinyplatform.slnx`, a solution filter per library, and a root `Directory.Build.props`
- [x] Links to the old repos point at shinyorg/shinyplatform (numbered issues/PRs and blog posts left as they were)
- [ ] Per-library version files + `ProjectReference` between libraries (pilot: httpserver + documentdb)
- [ ] Central package versions at the root (each library still pins its own in `Directory.Packages.props`)
- [ ] Create the `lib:<library>` labels the issue forms apply
