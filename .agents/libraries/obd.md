# Shiny.Obd — Working Notes

> Notes for `libs/obd/` (the obd library). Read the root [AGENTS.md](../../AGENTS.md) first; this file adds what's specific here.
> Paths are relative to `libs/obd/` unless they start with `docs/`, `skills/`, `libs/` or `.github/` (repo root).

Guidance for maintaining this repo. Code lives in `src/`, tests in `tests/`, the published Claude
Code skill in `skills/plugins/shiny/skills/` (repo root), and the public documentation site in is the monorepo's
`docs/` folder (rendered to https://shinylib.net/client/obd).

Shiny.Obd is an OBD-II vehicle communication library for .NET built on a command-object pattern with
generic return types. The core lives in `src/Shiny.Obd`: an `IObdCommand<T>` / `ObdCommand<T>` issues
ELM327/STN AT+PID commands and parses the hex response into a typed result; `IObdConnection` drives
an adapter over a pluggable `IObdTransport`; adapter auto-detection picks an `IObdAdapterProfile`
(`Elm327AdapterProfile`, `ObdLinkAdapterProfile`) via ATI probing; and `IObdDeviceScanner` /
`ObdDiscoveredDevice` surface adapters before connecting. `src/Shiny.Obd.Ble` is the BLE transport
(`BleObdTransport`, `BleObdDeviceScanner`) layered on **Shiny.BluetoothLE**, wired up through
`AddShinyObdBluetoothLE()`. The whole API is task-based — no Reactive Extensions in consuming code.

## After every new feature or fix

A change is not "done" until the four artifacts below are in sync. Do all of them in the same
change unless there's a reason not to.

1. **Code + tests** (`src/`, `tests/`)
   - New behavior generally lands as a command (`Shiny.Obd`) or a transport/scanner concern
     (`Shiny.Obd.Ble`). A new transport must satisfy `IObdTransport`; a new adapter quirk belongs in
     an `IObdAdapterProfile`, not scattered through the connection.
   - Run the suite before considering the change complete:
     `dotnet test tests/Shiny.Obd.Tests/Shiny.Obd.Tests.csproj` (the core libs build via `obd.build.slnf`).

2. **Documentation site** (`docs/src/content/docs/obd/`)
   - Update the relevant feature page (`index.mdx`, `commands.md`, `connection.md`, `transports.md`,
     `ble.md`).
   - Add a **release note** — see the release-note rules below.
   - Pages are `.md`/`.mdx`; release notes use the `<RN>` component
     (`import RN from '/src/components/ReleaseNote.astro'`), with `type="feature|enhancement|fix|breaking"`.

3. **Skill** (`skills/plugins/shiny/skills/shiny-obd/SKILL.md`)
   - This is the source of the published `shiny-obd` Claude Code skill — the agent-facing
     "how to generate correct code" doc; edit it in the repo-root `skills/plugins/shiny/skills/`; merging to `main` publishes it (users install the plugin from this repo).
   - Keep `SKILL.md` aligned with the code. Update the `triggers:` keyword list near the top when a
     new public type / command / transport is introduced.
   - If the default or recommended pattern changes, the skill's default guidance must change too.

4. **readme.md** (repo root)
   - This file is packed into every NuGet package (`PackageReadmeFile` in `Directory.Build.props`).
     Update the feature list and any inline guidance when behavior changes.

## Release notes

Release notes live in the docs site (`docs/`) at
`docs/src/content/docs/obd/release-notes.mdx`.

**Which version does a note go against?** The next release tag. Releases are tag based (see
`.github/workflows/release.yml`): pushing `v2.0.0` (or `v2.0.0-beta.1`) to `main` builds, tests and pushes every
package at that version. Nothing in the repo holds the version; local and CI builds are `0.0.0-dev`. Put notes
under the version that will be tagged next, the raw version only (a `v2.0.0-beta.1` tag → `v2.0.0`). When unsure
which version is next, ask.

**Heading style — match the existing file.** Sections are headed `## v<version>` with a `v` prefix
(`## v1.0.0 - TBD`). Newest version section stays at the top of the file.

**If the version isn't released yet (beta / prerelease, or work-in-progress for the next version):**
- If a `## v<version> - TBD` heading already exists, **add the note under that existing section**. If
  you're modifying a feature that hasn't shipped yet (already an entry under a `TBD` section), edit
  that existing entry in place rather than adding a duplicate.
- If no section exists for that version yet, **create a new `## v<version> - TBD` heading** at the top
  and add the note there.

**If the version is a final release**, the section is dated (`## v1.0.0 - June 28, 2026`); add the note
under the matching dated section (or promote the `TBD` section to a dated one when cutting the
release).

Each note is a single `<RN>` line. Use `type="breaking"` for breaking changes (it's its own note
type here, not a flag).

## Blog posts (only when explicitly requested)

Follow [.agents/blog-posts.md](../blog-posts.md). Use `<NugetBadge name="Shiny.Obd" />` for this library.

